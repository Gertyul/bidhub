import { useState } from 'react';
import { Input } from '@/shared/ui/Input';

type CommittedInputProps = {
  label: string;
  value: string;
  minimum: number;
  maximum: number;
  prefix?: string;
  onCommit: (value: string) => void;
};

export function CommittedInput({ label, value, minimum, maximum, prefix, onCommit }: CommittedInputProps) {
  const [draft, setDraft] = useState({ text: value, source: value });
  if (draft.source !== value) setDraft({ text: value, source: value });

  const text = draft.text.trim().replaceAll(',', '');
  const number = Number(text);
  const valid = text === '' || (/^\d{1,9}$/.test(text) && number >= minimum && number <= maximum);

  const commit = () => {
    if (valid && text !== value) onCommit(text);
  };

  return (
    <Input
      label={label}
      inputMode="numeric"
      autoComplete="off"
      placeholder="Any"
      icon={prefix && <span className="text-soft">{prefix}</span>}
      value={draft.text}
      error={
        valid
          ? undefined
          : `A whole number from ${minimum.toLocaleString('en-US')} to ${maximum.toLocaleString('en-US')}`
      }
      onChange={(event) => setDraft({ text: event.target.value, source: value })}
      onBlur={commit}
      onKeyDown={(event) => {
        if (event.key === 'Enter') commit();
      }}
    />
  );
}
