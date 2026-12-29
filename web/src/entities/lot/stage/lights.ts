type Rgb = [number, number, number];

export type Light = {
  key: number;
  rim: number;
  wall: number;
  beam: number;
  number: number;
  ambient: number;
  saturation: number;
  spot: number;
  keyX: number;
  rimX: number;
  keyColor: Rgb;
  rimColor: Rgb;
  wallColor: Rgb;
};

export type StageLight = 'off' | 'idle' | 'leading' | 'outbid' | 'final' | 'finalOutbid' | 'sold';

export const lights: Record<StageLight, Light> = {
  off: {
    key: 0,
    rim: 0,
    wall: 0.08,
    beam: 0,
    number: 0.5,
    ambient: 0.004,
    saturation: 1,
    spot: 0.8,
    keyX: -0.42,
    rimX: 1,
    keyColor: [1, 0.88, 0.72],
    rimColor: [0.5, 0.7, 0.8],
    wallColor: [0.012, 0.02, 0.022],
  },
  idle: {
    key: 1.75,
    rim: 1.2,
    wall: 0.95,
    beam: 2.3,
    number: 1,
    ambient: 0.06,
    saturation: 1,
    spot: 0.84,
    keyX: -0.42,
    rimX: 1,
    keyColor: [1, 0.89, 0.74],
    rimColor: [0.45, 0.72, 0.8],
    wallColor: [0.02, 0.04, 0.043],
  },
  leading: {
    key: 2.1,
    rim: 1,
    wall: 1.1,
    beam: 2.8,
    number: 1.1,
    ambient: 0.09,
    saturation: 1.06,
    spot: 1.02,
    keyX: -0.36,
    rimX: 1,
    keyColor: [1, 0.82, 0.55],
    rimColor: [1, 0.78, 0.5],
    wallColor: [0.062, 0.046, 0.024],
  },
  outbid: {
    key: 0.06,
    rim: 2.7,
    wall: 0.85,
    beam: 0.18,
    number: 0.8,
    ambient: 0.045,
    saturation: 0.35,
    spot: 0.8,
    keyX: -0.42,
    rimX: 1,
    keyColor: [0.6, 0.78, 1],
    rimColor: [0.42, 0.62, 1],
    wallColor: [0.01, 0.022, 0.046],
  },
  final: {
    key: 1.8,
    rim: 2.4,
    wall: 1.05,
    beam: 2,
    number: 1.5,
    ambient: 0.03,
    saturation: 1,
    spot: 0.62,
    keyX: -0.2,
    rimX: 1,
    keyColor: [1, 0.86, 0.7],
    rimColor: [1, 0.22, 0.08],
    wallColor: [0.23, 0.026, 0.01],
  },
  finalOutbid: {
    key: 0.05,
    rim: 3.4,
    wall: 1.35,
    beam: 0.1,
    number: 1.6,
    ambient: 0.02,
    saturation: 0.5,
    spot: 0.66,
    keyX: -0.2,
    rimX: 1,
    keyColor: [1, 0.5, 0.35],
    rimColor: [1, 0.24, 0.09],
    wallColor: [0.25, 0.024, 0.009],
  },
  sold: {
    key: 1.9,
    rim: 0.8,
    wall: 2,
    beam: 0.7,
    number: 1,
    ambient: 0.22,
    saturation: 1.05,
    spot: 1.5,
    keyX: -0.3,
    rimX: 1,
    keyColor: [1, 0.93, 0.82],
    rimColor: [1, 0.9, 0.75],
    wallColor: [0.085, 0.078, 0.064],
  },
};

export const isFinal = (light: StageLight) => light === 'final' || light === 'finalOutbid';

export const transitionRate = (light: StageLight) => {
  if (light === 'off') return 9;
  return light === 'outbid' || isFinal(light) ? 5 : 3;
};

export const beforeLampsWarm = (light: Light): Light => ({
  ...light,
  wall: 0.12,
  beam: 0,
  number: 0.2,
});

const mix = (from: number, to: number, amount: number) => from + (to - from) * amount;

const mixColor = (from: Rgb, to: Rgb, amount: number): Rgb => [
  mix(from[0], to[0], amount),
  mix(from[1], to[1], amount),
  mix(from[2], to[2], amount),
];

export const mixLight = (from: Light, to: Light, amount: number): Light => ({
  key: mix(from.key, to.key, amount),
  rim: mix(from.rim, to.rim, amount),
  wall: mix(from.wall, to.wall, amount),
  beam: mix(from.beam, to.beam, amount),
  number: mix(from.number, to.number, amount),
  ambient: mix(from.ambient, to.ambient, amount),
  saturation: mix(from.saturation, to.saturation, amount),
  spot: mix(from.spot, to.spot, amount),
  keyX: mix(from.keyX, to.keyX, amount),
  rimX: mix(from.rimX, to.rimX, amount),
  keyColor: mixColor(from.keyColor, to.keyColor, amount),
  rimColor: mixColor(from.rimColor, to.rimColor, amount),
  wallColor: mixColor(from.wallColor, to.wallColor, amount),
});
