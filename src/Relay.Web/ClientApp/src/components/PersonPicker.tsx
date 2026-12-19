import { useState } from 'react';
import { Autocomplete, TextField } from '@mui/material';
import type { PersonRef } from '../api/contracts';
import { useDebouncedValue } from '../hooks/useDebouncedValue';
import { peopleSearchEmptyText, usePeopleSearch } from '../hooks/usePeopleSearch';


export function PersonPicker({
  label,
  value,
  onChange,
  excluded = [],
  helperText,
  required = false,
  error,
  id,
}: {
  label: string;
  value: PersonRef[];
  onChange: (people: PersonRef[]) => void;

  excluded?: PersonRef[];
  helperText?: string;
  required?: boolean;
  /** An inline error, shown instead of the helper text. */
  error?: string | null;
  id?: string;
}) {
  const [input, setInput] = useState('');
  const query = useDebouncedValue(input, 300);

  const options = usePeopleSearch(query);

  const excludedGuids = new Set([...value, ...excluded].map((p) => p.guid));

  return (
    <Autocomplete
      multiple
      value={value}
      onChange={(_, people) => onChange(people)}
      inputValue={input}
      onInputChange={(_, newInput) => setInput(newInput)}
      options={(options.data ?? []).filter((p) => !excludedGuids.has(p.guid))}
      filterOptions={(x) => x}
      getOptionLabel={(person) => person.displayName}
      isOptionEqualToValue={(a, b) => a.guid === b.guid}
      loading={options.isFetching}
      noOptionsText={peopleSearchEmptyText(query, options)}
      renderInput={(params) => (
        <TextField {...params} id={id} label={label} required={required} error={!!error} helperText={error ?? helperText} />
      )}
    />
  );
}
