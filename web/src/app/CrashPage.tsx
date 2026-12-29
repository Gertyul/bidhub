import { SceneNotice } from '@/entities/lot/LotScene';
import { Button } from '@/shared/ui/Button';

export function CrashPage() {
  return (
    <main>
      <SceneNotice
        title="Something went wrong"
        text="The page stopped working. Reloading it usually helps."
        action={<Button onClick={() => window.location.reload()}>Reload the page</Button>}
        announced
      />
    </main>
  );
}
