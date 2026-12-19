import { useCallback, useState } from 'react';


export function useRowSelection() {
  const [selected, setSelected] = useState<Set<number>>(new Set());

  const toggle = useCallback(
    (id: number) =>
      setSelected((prev) => {
        const next = new Set(prev);
        if (next.has(id)) next.delete(id);
        else next.add(id);
        return next;
      }),
    [],
  );

  const toggleAll = useCallback(
    (ids: number[]) =>
      setSelected((prev) => (ids.length > 0 && ids.every((id) => prev.has(id)) ? new Set() : new Set(ids))),
    [],
  );

  const clear = useCallback(() => setSelected(new Set()), []);

  return { selected, toggle, toggleAll, clear };
}
