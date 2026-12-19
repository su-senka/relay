import { createContext, useContext } from 'react';
import { currentYear } from '../lib/format';


export const yearOptions = Array.from({ length: 7 }, (_, i) => currentYear + 1 - i);

export interface YearContextValue {
  
  year: number;
  setYear: (year: number) => void;
}

export const YearContext = createContext<YearContextValue>({
  year: currentYear,
  setYear: () => {},
});

export function useSelectedYear() {
  return useContext(YearContext);
}
