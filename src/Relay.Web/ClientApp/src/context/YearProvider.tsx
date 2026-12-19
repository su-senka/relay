import { useMemo, useState, type ReactNode } from 'react';
import { currentYear } from '../lib/format';
import { YearContext, yearOptions } from './year';

const storageKey = 'relay.selectedYear';

function readStoredYear(): number {
  const stored = Number(window.localStorage.getItem(storageKey));
  return yearOptions.includes(stored) ? stored : currentYear;
}


export function YearProvider({ children }: { children: ReactNode }) {
  const [year, setYearState] = useState(readStoredYear);

  const value = useMemo(
    () => ({
      year,
      setYear: (next: number) => {
        window.localStorage.setItem(storageKey, String(next));
        setYearState(next);
      },
    }),
    [year],
  );

  return <YearContext.Provider value={value}>{children}</YearContext.Provider>;
}
