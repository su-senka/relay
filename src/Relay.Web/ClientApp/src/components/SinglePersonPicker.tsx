import { useState } from 'react';
import { Autocomplete, TextField } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { peopleApi } from '../api/clients/lookups';
import type { PersonRef } from '../api/contracts';
import { useDebouncedValue } from '../hooks/useDebouncedValue';


export function SinglePersonPicker({
  label,
  value,
  onChange,
  required,
}: {
  label: string;
  value: PersonRef | null;
  onChange: (person: PersonRef | null) => void;
  required?: boolean;
}) {
  const [input, setInput] = useState('');
  const query = useDebouncedValue(input, 300);

  const options = useQuery({
    queryKey: ['people', 'search', query],
    queryFn: () => peopleApi.search(query),
    enabled: query.trim().length >= 2,
    staleTime: 60_000,
  });

  return (
    <Autocomplete
      size="small"
      value={value}
      onChange={(_, person) => onChange(person)}
      inputValue={input}
      onInputChange={(_, newInput) => setInput(newInput)}
      options={options.data ?? []}
      filterOptions={(x) => x} 
      getOptionLabel={(person) => person.displayName}
      isOptionEqualToValue={(a, b) => a.guid === b.guid}
      loading={options.isFetching}
      noOptionsText={query.trim().length < 2 ? 'Zadejte alespoň 2 znaky' : 'Nikdo nenalezen'}
      renderInput={(params) => <TextField {...params} label={label} required={required} />}
    />
  );
}
