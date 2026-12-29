export const numberMargin = 40;

export const drawNumber = async (label: string) => {
  const font = "500 22px 'Bodoni Moda'";
  await document.fonts.load(font);
  const canvas = document.createElement('canvas');
  const context = canvas.getContext('2d');
  if (!context) throw new Error('A 2D canvas is not available.');
  const height = 620;
  const scale = height / 22;
  context.font = font;
  canvas.width = context.measureText(label).width * scale + numberMargin * 2;
  canvas.height = height * 0.86;
  context.scale(scale, scale);
  context.font = font;
  context.fillStyle = '#fff';
  context.fillText(label, numberMargin / scale, 22 * 0.78);
  return canvas;
};
