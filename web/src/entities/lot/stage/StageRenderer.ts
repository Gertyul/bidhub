import type { LotImage } from '../lot';
import { drawNumber, numberMargin } from './drawNumber';
import {
  beforeLampsWarm,
  isFinal,
  lights,
  mixLight,
  transitionRate,
  type Light,
  type StageLight,
} from './lights';
import {
  fitObject,
  mixPlacement,
  placeNumberBeside,
  placeObject,
  type NumberPicture,
  type Placement,
  type StageLayout,
} from './placement';
import { fragmentShader, vertexShader } from './shaders';

const maxPixelRatio = 1.5;
const lowestQuality = 0.55;
const slowFrameSeconds = 0.024;
const stillFrameTime = 12_000;
const warmUpMs = 1800;
const warmUpRate = 1.7;

const uniformNames = [
  'R',
  'T',
  'D',
  'C',
  'N',
  'M',
  'O',
  'NR',
  'kc',
  'rc',
  'wc',
  'key',
  'rim',
  'wall',
  'spot',
  'beam',
  'num',
  'amb',
  'sat',
  'kx',
  'rx',
  'ptr',
  'panel',
  'bare',
] as const;

type Uniforms = Record<(typeof uniformNames)[number], WebGLUniformLocation | null>;

type Subject = {
  color: WebGLTexture;
  normal: WebGLTexture;
  number: WebGLTexture;
  aspectRatio: number;
  numberPicture: NumberPicture;
  panel: boolean;
  bare: boolean;
};

const loadImage = async (src: string) => {
  const image = new Image();
  image.crossOrigin = 'anonymous';
  image.src = src;
  await image.decode();
  return image;
};

const strikeLevel = (seconds: number) => {
  if (seconds < 0.07) return 0.9;
  if (seconds < 0.15) return 0.06;
  if (seconds < 0.21) return 0.55;
  if (seconds < 0.33) return 0.1;
  return Math.min(1, 0.1 + (seconds - 0.33) * 1.6);
};

const smoothing = (seconds: number, rate: number) => 1 - Math.exp(-seconds * rate);

export type StageOptions = {
  layout: StageLayout;
  still: boolean;
  quietStart: boolean;
  onDrawn: () => void;
  onError: () => void;
};

const softwareRenderer = /swiftshader|llvmpipe|softpipe|software|basic render/i;

const drawsInSoftware = (gl: WebGL2RenderingContext) => {
  const info = gl.getExtension('WEBGL_debug_renderer_info');
  return softwareRenderer.test(String(gl.getParameter(info ? info.UNMASKED_RENDERER_WEBGL : gl.RENDERER)));
};

export class StageRenderer {
  private readonly events = new AbortController();
  private readonly resizeObserver: ResizeObserver;
  private readonly visibilityObserver: IntersectionObserver;
  private uniforms: Uniforms;
  private program: WebGLProgram;
  private subject: Subject | undefined;
  private request: { image: LotImage; label: string } | undefined;
  private loadId = 0;
  private lightName: StageLight = 'idle';
  private light: Light = lights.off;
  private placement: Placement | undefined;
  private targetPlacement: Placement | undefined;
  private width = 0;
  private height = 0;
  private pixelRatio = 1;
  private quality = 1;
  private slowness = 0;
  private flash = 0;
  private pointer = 0;
  private pointerTarget = 0;
  private shownOnce = false;
  private changing = false;
  private warmUntil = 0;
  private strikeStartedAt: number | undefined;
  private frame = 0;
  private lastFrameAt = 0;
  private onScreen = false;
  private lost = false;
  private disposed = false;

  static create(canvas: HTMLCanvasElement, options: StageOptions) {
    const gl = canvas.getContext('webgl2', {
      antialias: false,
      alpha: false,
      powerPreference: 'high-performance',
    });
    if (!gl || (options.quietStart && drawsInSoftware(gl))) return undefined;
    return new StageRenderer(canvas, gl, options);
  }

  private constructor(
    private readonly canvas: HTMLCanvasElement,
    private readonly gl: WebGL2RenderingContext,
    private readonly options: StageOptions,
  ) {
    ({ program: this.program, uniforms: this.uniforms } = this.buildProgram());
    const { signal } = this.events;
    canvas.addEventListener('webglcontextlost', this.handleContextLost, { signal });
    canvas.addEventListener('webglcontextrestored', this.handleContextRestored, { signal });
    document.addEventListener('visibilitychange', this.updateLoop, { signal });
    window.addEventListener('pointermove', this.followPointer, { signal, passive: true });
    this.resizeObserver = new ResizeObserver(() => this.resize());
    this.resizeObserver.observe(canvas);
    this.visibilityObserver = new IntersectionObserver(
      (entries) => {
        this.onScreen = entries.at(-1)?.isIntersecting ?? false;
        this.updateLoop();
      },
      { threshold: 0.02 },
    );
    this.visibilityObserver.observe(canvas);
    this.resize();
  }

  async show(image: LotImage, label: string) {
    const id = ++this.loadId;
    this.request = { image, label };
    this.changing = this.subject !== undefined;
    try {
      const [color, normal, number] = await Promise.all([
        loadImage(image.src),
        image.kind === 'cutout' && image.normalSrc ? loadImage(image.normalSrc) : undefined,
        drawNumber(label),
      ]);
      if (id !== this.loadId || this.disposed || this.lost) return;
      this.changing = false;
      this.releaseSubject();
      this.subject = {
        color: this.createTexture(color, true),
        normal: normal ? this.createTexture(normal, false) : this.createFlatNormal(),
        number: this.createTexture(number, true),
        aspectRatio: color.naturalWidth / color.naturalHeight,
        numberPicture: {
          digits: label.length,
          widthRatio: number.width / number.height,
          marginRatio: numberMargin / number.height,
        },
        panel: image.kind === 'photo',
        bare: !normal,
      };
      this.bindSubject(this.subject);
      this.placement = this.targetPlacement;
      if (this.options.still) {
        this.drawStill();
      } else {
        const quiet = this.options.quietStart && !this.shownOnce;
        this.light = quiet ? beforeLampsWarm(lights[this.lightName]) : lights.off;
        this.warmUntil = quiet ? performance.now() + warmUpMs : 0;
        this.strikeStartedAt = quiet ? undefined : performance.now();
        this.updateLoop();
      }
      this.shownOnce = true;
    } catch {
      if (id === this.loadId && !this.disposed) this.options.onError();
    }
  }

  setLight(name: StageLight) {
    this.lightName = name;
    if (this.options.still) this.drawStill();
  }

  pulse(strength: number) {
    if (!this.options.still) this.flash = strength;
  }

  dispose() {
    if (this.disposed) return;
    this.disposed = true;
    this.events.abort();
    this.resizeObserver.disconnect();
    this.visibilityObserver.disconnect();
    cancelAnimationFrame(this.frame);
    this.frame = 0;
    this.releaseSubject();
    this.gl.deleteProgram(this.program);
    this.gl.getExtension('WEBGL_lose_context')?.loseContext();
  }

  private readonly handleContextLost = (event: Event) => {
    event.preventDefault();
    this.lost = true;
    this.subject = undefined;
    this.updateLoop();
  };

  private readonly handleContextRestored = () => {
    this.lost = false;
    ({ program: this.program, uniforms: this.uniforms } = this.buildProgram());
    if (this.request) void this.show(this.request.image, this.request.label);
  };

  private readonly followPointer = (event: PointerEvent) => {
    if (event.pointerType === 'mouse') this.pointerTarget = (event.clientX / window.innerWidth - 0.5) * 2;
  };

  private readonly updateLoop = () => {
    const visible = this.onScreen && !document.hidden;
    const active = visible && !this.lost && !this.disposed && this.subject !== undefined;
    if (this.options.still) {
      if (active) this.drawStill();
      return;
    }
    if (active && this.frame === 0) {
      this.lastFrameAt = performance.now();
      this.frame = requestAnimationFrame(this.tick);
    } else if (!active && this.frame !== 0) {
      cancelAnimationFrame(this.frame);
      this.frame = 0;
    }
  };

  private readonly tick = (now: number) => {
    const elapsed = Math.max(0, (now - this.lastFrameAt) / 1000);
    const seconds = Math.min(0.05, elapsed);
    this.lastFrameAt = now;
    const target = this.changing ? 'off' : this.lightName;
    const rate = now < this.warmUntil ? warmUpRate : transitionRate(target);
    this.light = mixLight(this.light, lights[target], smoothing(seconds, rate));
    if (this.placement && this.targetPlacement) {
      this.placement = mixPlacement(this.placement, this.targetPlacement, smoothing(seconds, 3.4));
    }
    this.pointer += (this.pointerTarget - this.pointer) * smoothing(seconds, 2.2);
    this.flash *= Math.exp(-seconds * 2.6);
    this.adaptQuality(seconds);
    this.draw(now);
    this.frame = requestAnimationFrame(this.tick);
  };

  private adaptQuality(seconds: number) {
    this.slowness = this.slowness * 0.96 + (seconds > slowFrameSeconds ? 0.04 : 0);
    if (this.slowness > 0.7 && this.quality > lowestQuality) {
      this.quality *= 0.8;
      this.slowness = 0;
      this.resizeCanvas();
    }
  }

  private resize() {
    const box = this.canvas.getBoundingClientRect();
    if (box.width === 0 || box.height === 0) return;
    this.width = box.width;
    this.height = box.height;
    this.resizeCanvas();
    this.targetPlacement = placeObject(this.options.layout, box.width, box.height, window.innerWidth);
    this.placement = this.targetPlacement;
    if (this.options.still) this.drawStill();
    else if (this.frame !== 0) this.draw(performance.now());
  }

  private resizeCanvas() {
    this.pixelRatio = Math.min(window.devicePixelRatio || 1, maxPixelRatio) * this.quality;
    this.canvas.width = Math.round(this.width * this.pixelRatio);
    this.canvas.height = Math.round(this.height * this.pixelRatio);
  }

  private drawStill() {
    if (!this.onScreen || document.hidden) return;
    this.light = lights[this.lightName];
    this.draw(stillFrameTime);
  }

  private draw(now: number) {
    const { gl, uniforms: u, light, subject, placement } = this;
    if (this.lost || this.disposed || !subject || !placement) return;
    const { width, height } = fitObject(placement, subject.aspectRatio);
    const beat =
      isFinal(this.lightName) && !this.options.still ? 0.72 + 0.5 * Math.exp(-((now / 1000) % 1) * 4.2) : 1;
    const gate = this.readStrike(now);

    gl.viewport(0, 0, this.canvas.width, this.canvas.height);
    gl.uniform2f(u.R, this.width, this.height);
    gl.uniform1f(u.T, (now / 1000) % 1000);
    gl.uniform1f(u.D, this.pixelRatio);
    gl.uniform4f(u.O, placement.x, placement.y, width, height);
    const number =
      this.options.layout === 'hero'
        ? placeNumberBeside(placement, width, subject.numberPicture)
        : {
            x: placement.numberX,
            y: placement.numberY,
            width: placement.numberHeight * subject.numberPicture.widthRatio,
            height: placement.numberHeight,
          };
    gl.uniform4f(u.NR, number.x, number.y, number.width, number.height);
    gl.uniform3fv(u.kc, light.keyColor);
    gl.uniform3fv(u.rc, light.rimColor);
    gl.uniform3fv(u.wc, light.wallColor);
    gl.uniform1f(u.key, (light.key + this.flash * 0.8) * gate);
    gl.uniform1f(u.rim, light.rim * beat);
    gl.uniform1f(u.wall, (light.wall * beat + this.flash * 0.3) * (0.4 + 0.6 * gate));
    gl.uniform1f(u.beam, (light.beam + this.flash) * gate);
    gl.uniform1f(u.spot, light.spot);
    gl.uniform1f(u.num, light.number);
    gl.uniform1f(u.amb, light.ambient);
    gl.uniform1f(u.sat, light.saturation);
    gl.uniform1f(u.kx, light.keyX);
    gl.uniform1f(u.rx, light.rimX);
    gl.uniform1f(u.panel, subject.panel ? 1 : 0);
    gl.uniform1f(u.bare, subject.bare ? 1 : 0);
    gl.uniform2f(u.ptr, this.pointer, 0);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    if (this.canvas.dataset.drawn) return;
    this.canvas.dataset.drawn = 'true';
    this.options.onDrawn();
  }

  private readStrike(now: number) {
    if (this.strikeStartedAt === undefined) return 1;
    const seconds = (now - this.strikeStartedAt) / 1000;
    if (seconds > 0.95) this.strikeStartedAt = undefined;
    return strikeLevel(seconds);
  }

  private buildProgram() {
    const { gl } = this;
    const program = gl.createProgram();
    for (const [type, source] of [
      [gl.VERTEX_SHADER, vertexShader],
      [gl.FRAGMENT_SHADER, fragmentShader],
    ] as const) {
      const shader = gl.createShader(type);
      if (!shader) continue;
      gl.shaderSource(shader, source);
      gl.compileShader(shader);
      gl.attachShader(program, shader);
      gl.deleteShader(shader);
    }
    gl.linkProgram(program);
    if (!gl.getProgramParameter(program, gl.LINK_STATUS) && !gl.isContextLost()) {
      throw new Error(gl.getProgramInfoLog(program) ?? 'The stage shader did not link.');
    }
    gl.useProgram(program);
    const uniforms = Object.fromEntries(
      uniformNames.map((name) => [name, gl.getUniformLocation(program, name)]),
    ) as Uniforms;
    gl.uniform1i(uniforms.C, 0);
    gl.uniform1i(uniforms.N, 1);
    gl.uniform1i(uniforms.M, 2);
    return { program, uniforms };
  }

  private createTexture(source: TexImageSource, premultiply: boolean) {
    const { gl } = this;
    const texture = gl.createTexture();
    gl.activeTexture(gl.TEXTURE3);
    gl.bindTexture(gl.TEXTURE_2D, texture);
    gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, premultiply);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, source);
    gl.generateMipmap(gl.TEXTURE_2D);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    return texture;
  }

  private createFlatNormal() {
    return this.createTexture(new ImageData(new Uint8ClampedArray([128, 128, 255, 255]), 1, 1), false);
  }

  private bindSubject(subject: Subject) {
    const { gl } = this;
    [subject.color, subject.normal, subject.number].forEach((texture, unit) => {
      gl.activeTexture(gl.TEXTURE0 + unit);
      gl.bindTexture(gl.TEXTURE_2D, texture);
    });
  }

  private releaseSubject() {
    if (!this.subject) return;
    this.gl.deleteTexture(this.subject.color);
    this.gl.deleteTexture(this.subject.normal);
    this.gl.deleteTexture(this.subject.number);
    this.subject = undefined;
  }
}
