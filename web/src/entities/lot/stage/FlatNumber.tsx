import { useEffect, useRef } from 'react';
import { drawNumber, numberMargin } from './drawNumber';
import { fitObject, placeNumberBeside, placeObject } from './placement';

export default function FlatNumber({ lotNumber, ratio }: { lotNumber: number; ratio: number }) {
  const host = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const element = host.current;
    if (!element) return;
    let observer: ResizeObserver | undefined;
    let removed = false;
    const label = String(lotNumber);

    const show = async () => {
      const canvas = await drawNumber(label);
      if (removed) return;
      const picture = {
        digits: label.length,
        widthRatio: canvas.width / canvas.height,
        marginRatio: numberMargin / canvas.height,
      };
      const place = () => {
        const placement = placeObject('hero', element.clientWidth, element.clientHeight, window.innerWidth);
        const box = placeNumberBeside(placement, fitObject(placement, ratio).width, picture);
        canvas.style.left = `${box.x - box.width / 2}px`;
        canvas.style.top = `${box.y - box.height / 2}px`;
        canvas.style.width = `${box.width}px`;
        canvas.style.height = `${box.height}px`;
      };
      element.replaceChildren(canvas);
      observer = new ResizeObserver(place);
      observer.observe(element);
    };

    show().catch(() => undefined);
    return () => {
      removed = true;
      observer?.disconnect();
      element.replaceChildren();
    };
  }, [lotNumber, ratio]);

  return <div ref={host} aria-hidden="true" className="lot-stage__number" />;
}
