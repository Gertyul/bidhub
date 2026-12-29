import type { CategoryDefinition } from '@/entities/lot/queries';
import { NativeSelect } from '@/shared/ui/NativeSelect';
import { attributeKey, maximumPrice, type CatalogueState } from './catalogueState';
import { CommittedInput } from './CommittedInput';

type Attribute = CategoryDefinition['attributes'][number];

type FilterPanelProps = {
  id: string;
  state: CatalogueState;
  attributes: Attribute[];
  onChange: (change: Partial<CatalogueState>) => void;
};

const anyOption = { value: '', label: 'Any' };
const yesOrNo = [
  { value: 'true', label: 'Yes' },
  { value: 'false', label: 'No' },
];

const toPrice = (text: string) => (text === '' ? null : Number(text));
const fromPrice = (price: number | null) => (price === null ? '' : String(price));

export function FilterPanel({ id, state, attributes, onChange }: FilterPanelProps) {
  const setAttribute = (name: string, value: string) => {
    const rest = Object.entries(state.attributes).filter(([key]) => key !== name);
    onChange({ attributes: Object.fromEntries(value ? [...rest, [name, value]] : rest) });
  };

  const renderAttribute = ({ key, name, type, options, minimum, maximum }: Attribute) => {
    if (type === 'Number') {
      return (['from', 'to'] as const).map((bound) => {
        const parameter = attributeKey(key, bound);
        return (
          <CommittedInput
            key={parameter}
            label={`${name}, ${bound}`}
            value={state.attributes[parameter] ?? ''}
            minimum={minimum ?? 0}
            maximum={maximum ?? 999_999_999}
            onCommit={(value) => setAttribute(parameter, value)}
          />
        );
      });
    }
    const choices = type === 'Boolean' ? yesOrNo : options?.map((value) => ({ value, label: value }));
    if (!choices) return null;
    const parameter = attributeKey(key);
    return (
      <NativeSelect
        key={parameter}
        label={name}
        options={[anyOption, ...choices]}
        value={state.attributes[parameter] ?? ''}
        onValueChange={(value) => setAttribute(parameter, value)}
      />
    );
  };

  return (
    <div id={id} className="filter-panel">
      <CommittedInput
        label="Starting price, from"
        prefix="$"
        value={fromPrice(state.minPrice)}
        minimum={0}
        maximum={maximumPrice}
        onCommit={(value) => onChange({ minPrice: toPrice(value) })}
      />
      <CommittedInput
        label="Starting price, to"
        prefix="$"
        value={fromPrice(state.maxPrice)}
        minimum={0}
        maximum={maximumPrice}
        onCommit={(value) => onChange({ maxPrice: toPrice(value) })}
      />
      {attributes.map(renderAttribute)}
      {!state.category && (
        <p className="filter-panel__hint">Choose a category to filter by type, year and size.</p>
      )}
    </div>
  );
}
