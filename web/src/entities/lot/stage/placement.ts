export type StageLayout = 'room' | 'hero';

export type Placement = {
  x: number;
  y: number;
  height: number;
  maxWidth: number;
  numberX: number;
  numberY: number;
  numberHeight: number;
};

const compactWidth = 900;

const compactPlacement = (layout: StageLayout, width: number, height: number): Placement =>
  layout === 'hero'
    ? {
        x: width * 0.66,
        y: height * 0.44 - 14,
        height: height * 0.33,
        maxWidth: width * 0.5,
        numberX: 16,
        numberY: height * 0.075,
        numberHeight: height * 0.36,
      }
    : {
        x: width * 0.5,
        y: height * (height < 690 ? 0.43 : 0.455),
        height: height * 0.29,
        maxWidth: width * 0.6,
        numberX: width * 0.5,
        numberY: height * 0.33,
        numberHeight: height * 0.3,
      };

const widePlacement = (layout: StageLayout, width: number, height: number): Placement =>
  layout === 'hero'
    ? {
        x: width * 0.66,
        y: height * 0.795,
        height: height * 0.66,
        maxWidth: width * 0.33,
        numberX: Math.max(16, width * 0.034),
        numberY: height * 0.07,
        numberHeight: height * 0.66,
      }
    : {
        x: width * 0.5,
        y: height * 0.665,
        height: height * 0.555,
        maxWidth: width * 0.36,
        numberX: width * 0.5,
        numberY: height * 0.36,
        numberHeight: height * 0.66,
      };

export const placeObject = (
  layout: StageLayout,
  width: number,
  height: number,
  viewportWidth: number,
): Placement =>
  viewportWidth <= compactWidth
    ? compactPlacement(layout, width, height)
    : widePlacement(layout, width, height);

export const fitObject = (placement: Placement, aspectRatio: number) => {
  const width = Math.min(placement.height * aspectRatio, placement.maxWidth);
  return { width, height: width / aspectRatio };
};

export const mixPlacement = (from: Placement, to: Placement, amount: number): Placement => {
  const mix = (key: keyof Placement) => from[key] + (to[key] - from[key]) * amount;
  return {
    x: mix('x'),
    y: mix('y'),
    height: mix('height'),
    maxWidth: mix('maxWidth'),
    numberX: mix('numberX'),
    numberY: mix('numberY'),
    numberHeight: mix('numberHeight'),
  };
};

const hiddenDigitShare = 0.3;
const longNumberShare = 0.58;

export type NumberPicture = { digits: number; widthRatio: number; marginRatio: number };

export const placeNumberBeside = (
  { x, numberX: left, numberY: top, numberHeight }: Placement,
  objectWidth: number,
  { digits, widthRatio, marginRatio }: NumberPicture,
) => {
  const textRatio = widthRatio - marginRatio * 2;
  const hiddenRatio = (textRatio / digits) * hiddenDigitShare;
  const objectLeft = x - objectWidth / 2;
  const tallest = digits > 1 ? numberHeight * longNumberShare : numberHeight;
  const height = Math.max(1, Math.min(tallest, (objectLeft - left) / (textRatio - hiddenRatio)));
  const right = objectLeft + hiddenRatio * height;
  return { x: right - (textRatio * height) / 2, y: top + height / 2, width: widthRatio * height, height };
};
