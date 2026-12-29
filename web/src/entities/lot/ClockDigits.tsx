export function ClockDigits({ clock }: { clock: string }) {
  return Array.from(clock).map((character, index) => (
    <span
      key={`${clock.length}-${index}-${character}`}
      data-digit={/\d/.test(character) || undefined}
      className="countdown__character"
    >
      {character}
    </span>
  ));
}
