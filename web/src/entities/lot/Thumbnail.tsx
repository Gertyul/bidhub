import { useState } from 'react';
import { useSettled } from '@/shared/lib/useSettled';
import { Icon } from '@/shared/ui/Icon';

export function Thumbnail({ src, deferred = false }: { src: string | null; deferred?: boolean }) {
  const settled = useSettled();
  const [brokenSrc, setBrokenSrc] = useState<string>();

  return src && src !== brokenSrc ? (
    <img
      src={deferred && !settled ? undefined : src}
      alt=""
      decoding="async"
      className="thumbnail"
      onError={() => setBrokenSrc(src)}
    />
  ) : (
    <span className="thumbnail grid place-items-center text-mute">
      <Icon name="image" className="size-7" />
    </span>
  );
}
