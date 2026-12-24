import { useRef, useState } from 'react';
import LockOutlinedIcon from '@mui/icons-material/LockOutlined';
import { Box, Button, LinearProgress, ListItemText, Menu, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link } from 'react-router';
import { attachmentsApi } from '../../api/clients/attachments';
import { sectionsLookupApi } from '../../api/clients/lookups';
import { departmentsApi } from '../../api/clients/departments';
import { saveBlob } from '../../api/http';
import {
  ExportFormat,
  type AdminAttachmentFilters,
  type AdminAttachmentRow,
  type AttachmentSort,
  type AttachmentStateFilter,
  type PersonRef,
} from '../../api/contracts';
import { SegmentedControl } from '../../components/SegmentedControl';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { Surface } from '../../components/Surface';
import { useSelectedYear } from '../../context/year';
import { useDebouncedValue } from '../../hooks/useDebouncedValue';
import { formatFileSize } from '../../lib/attachmentUpload';
import { currentYear, formatAssignmentCode, formatDateTime, departmentOptionLabel } from '../../lib/format';
import { plural } from '../../lib/plural';
import { ExportMenu } from '../assignments/ExportMenu';
import { errorText } from './common';
import { AdminList, AdminRow, PanelShell, type Notify } from './shared';

/** The page size of the list. */
const PAGE_SIZE = 50;

const sorts: { value: AttachmentSort; label: string }[] = [
  { value: 'DateInsertedDesc', label: 'Newest' },
  { value: 'DateInsertedAsc', label: 'Oldest' },
  { value: 'NameAsc', label: 'By name' },
  { value: 'SizeDesc', label: 'Largest' },
];

const filesCount = (n: number) => `${n} ${plural(n, ['file', 'files'])}`;

type Props = { notify: Notify } & ({ mode: 'department'; departmentId: number } | { mode: 'app'; departmentId?: undefined });

/**
 * Admin → Attachments: every attachment of the department's year, shared-in tasks and locked ones included
 * (department admins already read those), deleted ones too, marked "Deleted" with no way to open them.
 * A super-admin sees all departments and may restore a deleted file.
 */
export function AttachmentsPanel(props: Props) {
  const { mode, notify } = props;
  const queryClient = useQueryClient();
  const { year: globalYear } = useSelectedYear();

  const [year, setYear] = useState(globalYear);
  const [state, setState] = useState<AttachmentStateFilter>('Active');
  const [sort, setSort] = useState<AttachmentSort>('DateInsertedDesc');
  const [name, setName] = useState('');
  const [code, setCode] = useState('');
  const [taskName, setTaskName] = useState('');
  const [author, setAuthor] = useState<PersonRef | null>(null);
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [sectionId, setSectionId] = useState<number | ''>('');
  const [appDepartment, setAppDepartment] = useState<number | ''>('');
  const [pageAt, setPageAt] = useState<{ key: string; page: number }>({ key: '', page: 0 });
  const [toDelete, setToDelete] = useState<AdminAttachmentRow | null>(null);

  const dName = useDebouncedValue(name.trim(), 300);
  const dCode = useDebouncedValue(code.trim(), 300);
  const dTaskName = useDebouncedValue(taskName.trim(), 300);

  const sections = useQuery({
    queryKey: ['sections', props.departmentId],
    queryFn: () => sectionsLookupApi.forDepartment(props.departmentId!),
    enabled: mode === 'department',
  });
  const departments = useQuery({ queryKey: ['departments', 'all'], queryFn: departmentsApi.all, enabled: mode === 'app' });

  const departmentId = mode === 'department' ? props.departmentId : appDepartment === '' ? null : appDepartment;
  const section = sections.data?.find((c) => c.id === sectionId);
  const base: Omit<AdminAttachmentFilters, 'skip' | 'take'> = {
    departmentId,
    year,
    state,
    sort,
    section: section ? { id: section.id, name: section.name } : null,
    name: dName || null,
    assignmentCode: dCode || null,
    assignmentName: dTaskName || null,
    addedBy: author?.guid ?? null,
    dateAddedFrom: from || null,
    dateAddedTo: to || null,
  };
  // A changed filter starts again at the first page.
  const key = JSON.stringify(base);
  const page = pageAt.key === key ? pageAt.page : 0;
  const filters: AdminAttachmentFilters = { ...base, skip: page * PAGE_SIZE, take: PAGE_SIZE };

  const list = useQuery({
    queryKey: ['attachments', 'admin', filters],
    queryFn: () => attachmentsApi.adminList(filters),
    placeholderData: keepPreviousData,
  });
  const rows = list.data?.items ?? [];
  const total = list.data?.total ?? 0;
  const pages = Math.max(1, Math.ceil(total / PAGE_SIZE));
  const refetch = () => queryClient.invalidateQueries({ queryKey: ['attachments'] });

  const download = useMutation({
    mutationFn: async (id: number) => {
      const { blob, fileName } = await attachmentsApi.download(id);
      saveBlob(blob, fileName);
    },
    onError: (e) => notify.error(errorText(e, "Couldn't download the file.")),
  });
  const remove = useMutation({
    mutationFn: (id: number) => attachmentsApi.remove(id),
    onSuccess: () => {
      notify('Attachment deleted.');
      void refetch();
    },
    onError: (e) => notify.error(errorText(e, "Couldn't delete the attachment.")),
    onSettled: () => setToDelete(null),
  });
  const restore = useMutation({
    mutationFn: (id: number) => attachmentsApi.restore(id),
    onSuccess: () => {
      notify('Attachment restored.');
      void refetch();
    },
    // The server says why (name taken, task deleted, file missing).
    onError: (e) => notify.error(errorText(e, "Couldn't restore the attachment.")),
  });
  const exporting = useMutation({
    mutationFn: async (format: ExportFormat) => {
      const { blob, fileName } = await attachmentsApi.adminExport({ ...base, skip: 0, take: PAGE_SIZE }, format);
      saveBlob(blob, fileName);
    },
    onError: (e) => notify.error(errorText(e, "Couldn't create the export.")),
  });

  const years = [currentYear - 1, currentYear, currentYear + 1];
  const heading = mode === 'department' ? 'Department attachments' : 'Attachments of all departments';

  return (
    <>
      <PanelShell
        title="Attachments"
        subtitle={
          mode === 'department'
            ? "Files on the department's tasks, shared and locked tasks included."
            : 'Files on every department\'s tasks; deleted ones can be restored.'
        }
        headerExtras={
          <Stack spacing={2}>
            <Stack direction="row" spacing={2} useFlexGap sx={{ flexWrap: 'wrap', alignItems: 'center' }}>
              <SegmentedControl
                label="Year"
                value={year}
                onChange={setYear}
                segments={(years.includes(year) ? years : [...years, year].sort()).map((y) => ({ value: y, label: String(y) }))}
              />
              <SegmentedControl
                label="Attachment state"
                value={state}
                onChange={setState}
                segments={[
                  { value: 'Active', label: 'Active' },
                  { value: 'Deleted', label: 'Deleted' },
                  { value: 'All', label: 'All' },
                ]}
              />
              <ExportMenu
                count={undefined}
                pending={exporting.isPending}
                allowSubAssignments={false}
                disabled={total === 0}
                onExport={(format) => exporting.mutate(format)}
              />
            </Stack>
            <Box sx={{ display: 'grid', gap: 1.5, gridTemplateColumns: 'repeat(auto-fill, minmax(12rem, 1fr))' }}>
              <TextField size="small" label="File name" value={name} onChange={(e) => setName(e.target.value)} />
              <TextField size="small" label="Task number" value={code} onChange={(e) => setCode(e.target.value)} />
              <TextField size="small" label="Task name" value={taskName} onChange={(e) => setTaskName(e.target.value)} />
              <SinglePersonPicker label="Uploaded by" value={author} onChange={setAuthor} />
              <TextField
                size="small"
                type="date"
                label="Uploaded from"
                value={from}
                onChange={(e) => setFrom(e.target.value)}
                slotProps={{ inputLabel: { shrink: true } }}
              />
              <TextField
                size="small"
                type="date"
                label="Uploaded to"
                value={to}
                onChange={(e) => setTo(e.target.value)}
                slotProps={{ inputLabel: { shrink: true } }}
              />
              {mode === 'department' && (
                <TextField select size="small" label="Section" value={sectionId} onChange={(e) => setSectionId(e.target.value === '' ? '' : Number(e.target.value))}>
                  <MenuItem value="">All sections</MenuItem>
                  {(sections.data ?? []).map((c) => (
                    <MenuItem key={c.id} value={c.id}>
                      {c.name}
                    </MenuItem>
                  ))}
                </TextField>
              )}
              {mode === 'app' && (
                <TextField select size="small" label="Department" value={appDepartment} onChange={(e) => setAppDepartment(e.target.value === '' ? '' : Number(e.target.value))}>
                  <MenuItem value="">All departments</MenuItem>
                  {(departments.data ?? []).map((u) => (
                    <MenuItem key={u.id} value={u.id}>
                      {departmentOptionLabel(u)}
                    </MenuItem>
                  ))}
                </TextField>
              )}
              <TextField select size="small" label="Sort" value={sort} onChange={(e) => setSort(e.target.value as AttachmentSort)}>
                {sorts.map((s) => (
                  <MenuItem key={s.value} value={s.value}>
                    {s.label}
                  </MenuItem>
                ))}
              </TextField>
            </Box>
          </Stack>
        }
      >
        {list.isFetching && !list.isPending && <LinearProgress sx={{ mx: -2.5, height: 2 }} />}
        <AdminList
          label={heading}
          isPending={list.isPending}
          error={list.error}
          empty={rows.length === 0 ? 'No attachment matches the filter.' : null}
          bleedBottom={false}
        >
          {rows.map((row) => (
            <AdminRow
              key={row.id}
              primary={
                <>
                  {row.fileName}
                  {row.isHidden && (
                    <Typography
                      variant="caption"
                      component="span"
                      sx={{
                        color: 'text.secondary',
                        ml: 1
                      }}>
                      Deleted
                    </Typography>
                  )}
                </>
              }
              secondary={<RowDetail row={row} showDepartment={mode === 'app'} />}
              trailing={
                <RowMenu
                  row={row}
                  busy={download.isPending || remove.isPending || restore.isPending}
                  onDownload={() => download.mutate(row.id)}
                  onDelete={() => setToDelete(row)}
                  onRestore={() => restore.mutate(row.id)}
                />
              }
            />
          ))}
        </AdminList>

        <Stack
          direction="row"
          sx={{
            alignItems: 'center',
            justifyContent: 'space-between',
            mt: 2
          }}>
          <Typography variant="caption" aria-live="polite" sx={{
            color: 'text.secondary'
          }}>
            {total === 0 ? 'No files' : `${filesCount(total)}, page ${page + 1} of ${pages}`}
          </Typography>
          <Stack direction="row" spacing={1}>
            <Button color="inherit" size="small" disabled={page === 0} onClick={() => setPageAt({ key, page: page - 1 })}>
              Previous
            </Button>
            <Button color="inherit" size="small" disabled={page + 1 >= pages} onClick={() => setPageAt({ key, page: page + 1 })}>
              Next
            </Button>
          </Stack>
        </Stack>
      </PanelShell>

      {mode === 'app' && <StorageAudit notify={notify} />}

      <ConfirmDialog
        open={toDelete !== null}
        title="Delete attachment"
        text={`Delete the attachment "${toDelete?.fileName ?? ''}"? The file stays in storage and an app admin can restore it.`}
        pending={remove.isPending}
        onConfirm={() => toDelete && remove.mutate(toDelete.id)}
        onClose={() => setToDelete(null)}
      />
    </>
  );
}

function RowDetail({ row, showDepartment }: { row: AdminAttachmentRow; showDepartment: boolean }) {
  const size = row.sizeBytes === null ? '—' : formatFileSize(row.sizeBytes);
  return (
    <>
      <Box component="span" sx={{ display: 'block' }}>
        {formatAssignmentCode(row.assignmentCode)} {row.assignmentName}
        {row.assignmentIsLocked && (
          <LockOutlinedIcon
            titleAccess="Locked task"
            sx={{ fontSize: '0.9rem', ml: 0.75, verticalAlign: 'text-bottom' }}
          />
        )}
      </Box>
      <Box component="span" sx={{ display: 'block' }}>
        {[
          row.author.displayName || 'Unknown author',
          formatDateTime(row.dateInserted),
          size,
          showDepartment ? `department ${row.primaryDepartmentCode}` : null,
          row.isSharedIn ? `shared from department ${row.primaryDepartmentCode}` : null,
        ]
          .filter(Boolean)
          .join(' · ')}
      </Box>
    </>
  );
}

function RowMenu({
  row,
  busy,
  onDownload,
  onDelete,
  onRestore,
}: {
  row: AdminAttachmentRow;
  busy: boolean;
  onDownload: () => void;
  onDelete: () => void;
  onRestore: () => void;
}) {
  const anchor = useRef<HTMLButtonElement>(null);
  const [open, setOpen] = useState(false);
  const run = (action: () => void) => () => {
    setOpen(false);
    action();
  };

  return (
    <>
      <Button
        ref={anchor}
        size="small"
        color="inherit"
        onClick={() => setOpen(true)}
        disabled={busy}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-label={`Actions for ${row.fileName}`}
        sx={{ color: 'text.secondary', flexShrink: 0, mr: -1 }}
      >
        Actions
      </Button>
      <Menu
        anchorEl={anchor.current}
        open={open}
        onClose={() => setOpen(false)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
        slotProps={{ list: { 'aria-label': `Actions for ${row.fileName}` } }}
      >
        {/* A deleted file is never opened, by anyone (SEC-05): no download, no viewer. */}
        {!row.isHidden && (
          <MenuItem onClick={run(onDownload)}>
            <ListItemText primary="Download" />
          </MenuItem>
        )}
        {!row.isHidden && (
          <MenuItem onClick={run(() => window.open(`/attachments/${row.id}/view`, '_blank', 'noopener'))}>
            <ListItemText primary="View" />
          </MenuItem>
        )}
        <MenuItem component={Link} to={`/assignments/${row.assignmentId}`} onClick={() => setOpen(false)}>
          <ListItemText primary="Go to task" />
        </MenuItem>
        {row.canRestore && (
          <MenuItem onClick={run(onRestore)}>
            <ListItemText primary="Restore" />
          </MenuItem>
        )}
        {row.canDelete && (
          <MenuItem onClick={run(onDelete)}>
            <ListItemText primary="Delete" />
          </MenuItem>
        )}
      </Menu>
    </>
  );
}

/** Rows in the database against files in storage. Read only: nothing here deletes a file. */
function StorageAudit({ notify }: { notify: Notify }) {
  const audit = useMutation({
    mutationFn: attachmentsApi.storageAudit,
    onError: (e) => notify.error(errorText(e, 'The storage check failed.')),
  });
  const result = audit.data;

  return (
    <Box sx={{ mt: 4 }}>
      <Surface
        title="Storage check"
        subtitle="Compares the database rows with the files in storage. Deletes nothing."
        action={
          <Button size="small" variant="outlined" onClick={() => audit.mutate()} disabled={audit.isPending}>
            {audit.isPending ? 'Checking…' : 'Check'}
          </Button>
        }
        sx={{ height: 'auto' }}
      >
        {result && !result.supported && (
          <Typography variant="body2" sx={{
            color: 'text.secondary'
          }}>
            This storage doesn't support the check.
          </Typography>
        )}
        {result?.supported && (
          <Stack spacing={2}>
            <Typography variant="body2">
              Database rows: {result.databaseRowCount} · files in storage: {result.storageFileCount} · missing:{' '}
              {result.missingFileCount} · orphaned: {result.orphanFileCount}
            </Typography>
            <PathList title="Missing files" paths={result.missingFiles} total={result.missingFileCount} />
            <PathList title="Orphaned files" paths={result.orphanFiles} total={result.orphanFileCount} />
          </Stack>
        )}
      </Surface>
    </Box>
  );
}

function PathList({ title, paths, total }: { title: string; paths: string[]; total: number }) {
  if (total === 0) return null;
  return (
    <Box>
      <Typography variant="subtitle2" component="h3" sx={{ mb: 0.5 }}>
        {title}
      </Typography>
      <Box
        component="ul"
        aria-label={title}
        sx={{ m: 0, p: 0, listStyle: 'none', maxHeight: '12rem', overflowY: 'auto', fontFamily: 'monospace', typography: 'caption' }}
      >
        {paths.map((p) => (
          <li key={p} style={{ overflowWrap: 'anywhere' }}>
            {p}
          </li>
        ))}
      </Box>
      {total > paths.length && (
        <Typography variant="caption" sx={{
          color: 'text.secondary'
        }}>
          Zobrazeno {paths.length} z {total}.
        </Typography>
      )}
    </Box>
  );
}
