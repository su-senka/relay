import { useState } from 'react';
import { Box, Button, LinearProgress, Stack, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import { SearchField } from '../../components/SearchField';
import { SegmentedControl } from '../../components/SegmentedControl';
import { useSelectedYear } from '../../context/year';
import { currentYear, formatAssignmentCode } from '../../lib/format';
import { plural } from '../../lib/plural';
import { matchesTransferSearch, type TransferPick } from '../../lib/transfer';
import { TransferSubtasksDialog } from '../assignments/TransferSubtasksDialog';
import { useTransfer } from '../assignments/useTransfer';
import { errorText } from './common';
import { AdminList, AdminRow, RowAction, PanelShell, type Notify } from './shared';

/** Fits a full top-level number, "1000 26 001", on one line. */
const CODE_WIDTH = '7rem';

type Marked = TransferPick & { children: TransferPick[] };

const tasksCount = (n: number) => `${n} ${plural(n, ['task', 'tasks'])}`;
const subTasksCount = (n: number) => `${n} ${plural(n, ['sub-task', 'sub-tasks'])}`;

function Heading({ children }: { children: string }) {
  return (
    <Typography variant="subtitle2" component="h3" sx={{ mt: 3, mb: 1 }}>
      {children}
    </Typography>
  );
}

/**
 * Moves top-level assignments (and chosen sub-assignments) into the next year. Pick from the
 * year's list, review the picks, then move them in one go. Sub-tasks left behind can follow later,
 * from "Already moved": they go under their parent's copy.
 */
export function TransferPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const { year: globalYear } = useSelectedYear();

  const [year, setYear] = useState(globalYear);
  const [marked, setMarked] = useState<Marked[]>([]);
  const [search, setSearch] = useState('');
  /** `later`: the parent has moved already; each picked sub-task goes on its own, under the parent's copy. */
  const [subDialog, setSubDialog] = useState<{ parent: TransferPick; subs: TransferPick[]; later: boolean } | null>(null);
  const [loadingSubs, setLoadingSubs] = useState<number | null>(null);

  const transfer = useTransfer({
    onDone: () => {
      notify(`${tasksCount(marked.length)} moved to ${year + 1}.`);
      setMarked([]);
    },
    onError: notify.error,
  });

  const base = useQuery({ queryKey: ['assignments', 'primarybase', year, departmentId], queryFn: () => assignmentsApi.primaryBase(year, departmentId) });

  const markedIds = new Set(marked.map((m) => m.id));
  const available = (base.data ?? []).filter((a) => !a.isTransfered && !markedIds.has(a.id) && matchesTransferSearch(a, search));
  const done = (base.data ?? []).filter((a) => a.isTransfered);
  const childCount = marked.reduce((n, m) => n + m.children.length, 0);
  const q = search.trim();

  /** The direct sub-tasks still in this year and not picked yet. */
  const loadSubs = async (item: TransferPick) => {
    setLoadingSubs(item.id);
    try {
      return (await assignmentsApi.subordinates(item.id))
        .filter((s) => !s.isTransfered && !markedIds.has(s.id))
        .map((s) => ({ id: s.id, code: s.code, name: s.name }));
    } catch (e) {
      notify.error(errorText(e, "Couldn't load the sub-tasks."));
      return null;
    } finally {
      setLoadingSubs(null);
    }
  };

  const pick = async (item: TransferPick) => {
    const subs = await loadSubs(item);
    if (subs === null) return;
    if (subs.length === 0) setMarked((prev) => [...prev, { ...item, children: [] }]);
    else setSubDialog({ parent: item, subs, later: false });
  };

  const pickLater = async (item: TransferPick) => {
    const subs = await loadSubs(item);
    if (subs === null) return;
    if (subs.length === 0) notify(`Task ${formatAssignmentCode(item.code)} has no other sub-tasks in ${year}.`);
    else setSubDialog({ parent: item, subs, later: true });
  };

  const move = () =>
    void transfer.check(
      marked.map((m) => ({ id: m.id, children: m.children })),
      year + 1,
      {
        title: `Move ${tasksCount(marked.length)} to ${year + 1}?`,
        text: childCount > 0 ? `Along with them: ${subTasksCount(childCount)}.` : 'They move without sub-tasks.',
        confirmLabel: 'Move',
      },
    );

  const years = [currentYear - 1, currentYear, currentYear + 1];

  return (
    <PanelShell
      title={`Transfer from ${year} to ${year + 1}`}
      subtitle="Pick top-level tasks, check the selection and move them to the next year."
      headerExtras={
        <SegmentedControl
          label="Year to move from"
          value={year}
          onChange={(y) => {
            setYear(y);
            setMarked([]);
          }}
          segments={(years.includes(year) ? years : [...years, year].sort()).map((y) => ({ value: y, label: String(y) }))}
        />
      }
    >
      {marked.length > 0 && (
        <>
          <Typography variant="subtitle2" component="h3" sx={{ mb: 1 }}>
            To move
          </Typography>
          <AdminList label="To move" isPending={false} error={null} empty={null} bleedBottom={false}>
            {marked.map((m) => (
              <AdminRow
                key={m.id}
                lead={formatAssignmentCode(m.code)}
                leadWidth={CODE_WIDTH}
                primary={m.name}
                secondary={m.children.length > 0 ? `+ ${subTasksCount(m.children.length)}` : undefined}
                trailing={
                  <RowAction onClick={() => setMarked((prev) => prev.filter((x) => x.id !== m.id))} label={`Remove ${m.name} from the transfer`}>
                    Remove
                  </RowAction>
                }
              />
            ))}
          </AdminList>
          <Stack
            direction="row"
            sx={{
              justifyContent: 'flex-end',
              mt: 2
            }}>
            <Button variant="contained" onClick={move} disabled={transfer.busy || !transfer.ready}>
              Move {tasksCount(marked.length)} to {year + 1}
            </Button>
          </Stack>
        </>
      )}

      <Heading>{`Tasks of ${year}`}</Heading>
      <Box sx={{ mb: 1.5 }}>
        <SearchField label="Search tasks" placeholder="Number or name" value={search} onChange={setSearch} />
      </Box>
      {loadingSubs !== null && <LinearProgress sx={{ mx: -2.5, height: 2 }} />}
      <AdminList
        label={`Tasks of ${year}`}
        isPending={base.isPending}
        error={base.error}
        empty={available.length === 0 ? (q ? 'No task matches the search.' : 'Every task is moved or selected.') : null}
        bleedBottom={done.length === 0}
      >
        {available.map((a) => (
          <AdminRow
            key={a.id}
            lead={formatAssignmentCode(a.code)}
            leadWidth={CODE_WIDTH}
            primary={a.name}
            trailing={
              <RowAction onClick={() => void pick(a)} disabled={loadingSubs !== null} label={`Pick ${a.name} to move`}>
                Select
              </RowAction>
            }
          />
        ))}
      </AdminList>

      {done.length > 0 && (
        <Box component="details" sx={{ mt: 2, '& > summary': { cursor: 'pointer', typography: 'subtitle2', py: 0.5 } }}>
          <summary>Already moved ({done.length})</summary>
          <Box sx={{ mt: 1 }}>
            <AdminList label="Already moved" isPending={false} error={null} empty={null}>
              {done.map((a) => (
                <AdminRow
                  key={a.id}
                  lead={formatAssignmentCode(a.code)}
                  leadWidth={CODE_WIDTH}
                  primary={a.name}
                  trailing={
                    <RowAction onClick={() => void pickLater(a)} disabled={loadingSubs !== null} label={`Move the sub-tasks of ${a.name}`}>
                      Move sub-tasks
                    </RowAction>
                  }
                />
              ))}
            </AdminList>
          </Box>
        </Box>
      )}

      <TransferSubtasksDialog
        open={subDialog !== null}
        parent={subDialog?.parent ?? null}
        subs={subDialog?.subs ?? []}
        year={year}
        submitLabel="Add to transfer"
        onSubmit={(picked) => {
          if (!subDialog) return;
          if (subDialog.later) setMarked((prev) => [...prev, ...picked.map((p) => ({ ...p, children: [] }))]);
          else setMarked((prev) => [...prev, { ...subDialog.parent, children: picked }]);
          setSubDialog(null);
        }}
        onClose={() => setSubDialog(null)}
      />

      {transfer.dialog}
    </PanelShell>
  );
}
