import { useState } from 'react';
import { Autocomplete, TextField } from '@mui/material';
import type { PersonRef } from '../api/contracts';
import { useDebouncedValue } from '../hooks/useDebouncedValue';
import { peopleSearchEmptyText, usePeopleSearch } from '../hooks/usePeopleSearch';

/** One person. `excluded` people are not offered; `disabled` shows the value read-only. */
export function SinglePersonPicker({
  label,
  value,
  onChange,
  required,
  excluded = [],
  error,
  helperText,
  disabled,
  id,
  size = 'small',
  autoFocus = false,
}: {
  label: string;
  value: PersonRef | null;
  onChange: (person: PersonRef | null) => void;
  required?: boolean;
  excluded?: PersonRef[];
  /** An inline error, shown instead of the helper text. */
  error?: string | null;
  helperText?: string;
  disabled?: boolean;
  id?: string;
  /** `small` in toolbars and popovers (Filters), `medium` beside the form's other fields. */
  size?: 'small' | 'medium';
  /** Focused when shown, in a popover that opens just to pick someone. */
  autoFocus?: boolean;
}) {
  const [input, setInput] = useState('');
  const query = useDebouncedValue(input, 300);
  const options = usePeopleSearch(query);
  const excludedGuids = new Set(excluded.map((p) => p.guid));

  return (
    <Autocomplete
      size={size}
      value={value}
      onChange={(_, person) => onChange(person)}
      inputValue={input}
      onInputChange={(_, newInput) => setInput(newInput)}
      options={(options.data ?? []).filter((p) => !excludedGuids.has(p.guid))}
      filterOptions={(x) => x}
      getOptionLabel={(person) => person.displayName}
      isOptionEqualToValue={(a, b) => a.guid === b.guid}
      loading={options.isFetching}
      disabled={disabled}
      noOptionsText={peopleSearchEmptyText(query, options)}
      renderInput={(params) => (
        <TextField {...params} id={id} label={label} required={required} autoFocus={autoFocus} error={!!error} helperText={error ?? helperText} />
      )}
    />
  );
}
