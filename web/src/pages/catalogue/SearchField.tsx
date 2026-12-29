import { useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router';
import { Icon } from '@/shared/ui/Icon';
import { Input } from '@/shared/ui/Input';
import { maximumSearchLength } from './catalogueState';

const typingPauseMs = 350;

export function SearchField({ value, onSearch }: { value: string; onSearch: (text: string) => void }) {
  const [draft, setDraft] = useState({ text: value, source: value });
  const input = useRef<HTMLInputElement>(null);
  const { hash, key } = useLocation();
  const text = draft.text.trim();

  if (draft.source !== value) {
    setDraft({ text: text === value ? draft.text : value, source: value });
  }

  useEffect(() => {
    if (hash === '#search') input.current?.focus();
  }, [hash, key]);

  useEffect(() => {
    if (text === value) return;
    const timer = setTimeout(() => onSearch(text), typingPauseMs);
    return () => clearTimeout(timer);
  }, [text, value, onSearch]);

  return (
    <form
      role="search"
      id="search"
      onSubmit={(event) => {
        event.preventDefault();
        onSearch(text);
      }}
    >
      <Input
        ref={input}
        type="search"
        label="Search lots"
        hideLabel
        placeholder="Search by object, material or maker"
        icon={<Icon name="search" />}
        maxLength={maximumSearchLength}
        autoComplete="off"
        enterKeyHint="search"
        value={draft.text}
        onChange={(event) => setDraft({ text: event.target.value, source: value })}
      />
    </form>
  );
}
