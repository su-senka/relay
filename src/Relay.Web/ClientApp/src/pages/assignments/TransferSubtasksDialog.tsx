import { useEffect, useState } from 'react';
import { Box, Checkbox, FormControlLabel, Stack, Typography } from '@mui/material';
import { FormDialog } from '../../components/FormDialog';
import { LongListBox } from '../../components/LongListBox';
import { SearchField } from '../../components/SearchField';
import { formatAssignmentCode } from '../../lib/format';
import { matchesTransferSearch, type TransferPick } from '../../lib/transfer';

/**
 * Which direct sub-tasks go along with a task into the next year. Nothing is checked at first;
 * "Select all" checks what the search shows. Unchecked ones stay in the old year and can follow
 * later. Admin → Year transfer and the detail page's "Carry over to next year…" both use it.
 */
export function TransferSubtasksDialog({
  open,
  parent,
  subs,
  year,
  submitLabel,
  onSubmit,
  onClose,
}: {
  open: boolean;
  parent: TransferPick | null;
  subs: TransferPick[];
  /** The year they stay in when not picked. */
  year: number;
  submitLabel: string;
  onSubmit: (picked: TransferPick[]) => void;
  onClose: () => void;
}) {
  const [selected, setSelected] = useState<Set<number>>(new Set());
  const [search, setSearch] = useState('');

  useEffect(() => {
    if (!open) return;
    setSelected(new Set());
    setSearch('');
  }, [open, parent?.id]);

  const shown = subs.filter((s) => matchesTransferSearch(s, search));
  const shownSelected = shown.filter((s) => selected.has(s.id)).length;
  const allShown = shown.length > 0 && shownSelected === shown.length;

  const toggle = (id: number, on: boolean) =>
    setSelected((prev) => {
      const next = new Set(prev);
      if (on) next.add(id);
      else next.delete(id);
      return next;
    });
  const toggleShown = () =>
    setSelected((prev) => {
      const next = new Set(prev);
      for (const s of shown) {
        if (allShown) next.delete(s.id);
        else next.add(s.id);
      }
      return next;
    });

  return (
    <FormDialog
      open={open}
      title="Move the sub-tasks too?"
      submitLabel={submitLabel}
      onSubmit={() => onSubmit(subs.filter((s) => selected.has(s.id)))}
      onClose={onClose}
    >
      <Typography variant="body2">
        The selected sub-tasks move with task {formatAssignmentCode(parent?.code)} {parent?.name}; the others stay in{' '}
        {year}.
      </Typography>
      <SearchField label="Search sub-tasks" placeholder="Number or name" value={search} onChange={setSearch} />
      <Stack>
        <FormControlLabel
          control={
            <Checkbox
              checked={allShown}
              indeterminate={shownSelected > 0 && !allShown}
              disabled={shown.length === 0}
              onChange={toggleShown}
            />
          }
          label={`Select all (${selected.size} of ${subs.length})`}
        />
        {shown.length === 0 ? (
          <Typography
            variant="body2"
            sx={{
              color: 'text.secondary',
              py: 1
            }}>
            No sub-task matches the search.
          </Typography>
        ) : (
          <LongListBox count={shown.length} label={`Sub-tasks: ${parent?.name ?? ''}`} showCount={false}>
            <Box role="group" aria-label="Sub-tasks" sx={{ display: 'flex', flexDirection: 'column', pl: 2 }}>
              {shown.map((sub) => (
                <FormControlLabel
                  key={sub.id}
                  control={<Checkbox checked={selected.has(sub.id)} onChange={(e) => toggle(sub.id, e.target.checked)} />}
                  label={`${formatAssignmentCode(sub.code)} ${sub.name}`}
                />
              ))}
            </Box>
          </LongListBox>
        )}
      </Stack>
    </FormDialog>
  );
}
