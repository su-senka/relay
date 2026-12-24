import { useMemo, type ReactNode } from 'react';
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded';
import ErrorOutlineRoundedIcon from '@mui/icons-material/ErrorOutlineRounded';
import LinkOffRoundedIcon from '@mui/icons-material/LinkOffRounded';
import { Box, Button, GlobalStyles, Skeleton, Stack, ThemeProvider, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from 'react-router';
import { assignmentsApi } from '../api/clients/assignments';
import { attachmentsApi } from '../api/clients/attachments';
import { changesApi } from '../api/clients/changes';
import type { HistoryEntry, HistoryFieldChange, HistoryItem } from '../api/contracts';
import { ApiError } from '../api/http';
import { Unavailable } from '../components/Unavailable';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { deadlineText } from '../lib/deadline';
import { assignmentStateLabel, closedFactLabel, formatAssignmentCode, formatDate, formatDateTime, departmentSectionLines } from '../lib/format';
import { changedFields, historyFieldText, reportHistory } from '../lib/historyFormat';
import { fallbackHistoryKind, historyKinds } from '../lib/historyLabels';
import { RichHtml } from '../components/RichHtml';
import { buildTheme } from '../theme';

/** On paper: A4 with even margins, white, nothing that only makes sense on a screen. */
const printStyles = (
  <GlobalStyles
    styles={{
      '@page': { size: 'A4', margin: '16mm 16mm 18mm' },
      '@media print': {
        '.no-print': { display: 'none !important' },
        'html, body': { background: 'white !important' },
        '.report-sheet': { boxShadow: 'none !important', borderRadius: '0 !important', padding: '0 !important', maxWidth: 'none !important' },
        '.report-canvas': { padding: '0 !important', background: 'white !important' },
        // A row, an attachment, a history entry, and a short block of facts each stay on one page;
        // a heading stays with what follows it.
        '.report-row, .report-block': { breakInside: 'avoid' },
        'h2, h3': { breakAfter: 'avoid', breakInside: 'avoid' },
      },
    }}
  />
);

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Box component="section" sx={{ mt: 4 }}>
      <Typography variant="subtitle1" component="h2" sx={{ fontWeight: 650, pb: 1, mb: 1.5, borderBottom: 1, borderColor: 'divider' }}>
        {title}
      </Typography>
      {children}
    </Box>
  );
}

/**
 * Label / value rows. Two columns from `sm`, stacked on a phone. Each row is its own box (not
 * `display: contents`, which print ignores `break-inside` on), so a row never splits across pages.
 */
function Facts({ rows }: { rows: [label: string, value: ReactNode][] }) {
  return (
    <Box component="dl" className="report-block" sx={{ m: 0, display: 'flex', flexDirection: 'column', gap: { xs: 0.25, sm: 0.75 } }}>
      {rows.map(([label, value]) => (
        <Box
          key={label}
          className="report-row"
          sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '11rem 1fr' }, columnGap: 2 }}
        >
          <Typography
            variant="body2"
            component="dt"
            sx={{
              color: 'text.secondary',
              pt: { xs: 1, sm: 0 }
            }}>
            {label}
          </Typography>
          <Typography variant="body2" component="dd" sx={{ m: 0, overflowWrap: 'anywhere' }}>
            {value}
          </Typography>
        </Box>
      ))}
    </Box>
  );
}

function Rows({ children }: { children: ReactNode }) {
  return (
    <Box component="ul" sx={{ listStyle: 'none', m: 0, p: 0, '& > li + li': { borderTop: 1, borderColor: 'divider' } }}>
      {children}
    </Box>
  );
}

function None({ children }: { children: ReactNode }) {
  return (
    <Typography variant="body2" sx={{
      color: 'text.secondary'
    }}>
      {children}
    </Typography>
  );
}

/** A field line, "Field: old → new"; one side only when there is nothing on the other. */
function ReportField({ field, fields }: { field: HistoryFieldChange; fields: HistoryFieldChange[] }) {
  const { label, from, to } = historyFieldText(field, fields);
  if (field.field === 'Description') {
    // The whole old and new text: a reader of the record must not have to guess what changed.
    return (
      <>
        {[
          ['Old description', field.from],
          ['New description', field.to],
        ].map(([title, html]) =>
          html ? (
            <Box key={title} sx={{ mt: 0.5, pl: 1.5, borderLeft: 2, borderColor: 'divider' }}>
              <Typography variant="caption" sx={{
                color: 'text.secondary'
              }}>
                {title}
              </Typography>
              <RichHtml html={html} gap="0.4em" sx={{ typography: 'body2' }} />
            </Box>
          ) : null,
        )}
      </>
    );
  }
  return (
    <Typography variant="body2" sx={{ overflowWrap: 'anywhere' }}>
      <Box component="span" sx={{ color: 'text.secondary' }}>
        {label}:{' '}
      </Box>
      {from && to ? `${from} → ${to}` : (to ?? from ?? '–')}
    </Typography>
  );
}

function ReportItem({ item }: { item: HistoryItem }) {
  const fields = changedFields(item);
  return (
    <Box sx={{ mt: 0.5 }}>
      <Typography variant="body2" sx={{ fontWeight: 500 }}>
        {(historyKinds[item.kind] ?? fallbackHistoryKind).label}
      </Typography>
      {fields.map((f, i) => (
        <ReportField key={`${f.field}-${i}`} field={f} fields={item.fields} />
      ))}
    </Box>
  );
}

function ReportEntry({ entry }: { entry: HistoryEntry }) {
  return (
    <Box
      component="li"
      className="report-row"
      sx={{ py: 0.75, display: 'grid', gridTemplateColumns: { xs: '1fr', sm: '11rem 1fr' }, columnGap: 2 }}
    >
      <Typography
        variant="body2"
        sx={{
          color: 'text.secondary',
          fontVariantNumeric: 'tabular-nums'
        }}>
        {formatDateTime(entry.occurredAtUtc)}
      </Typography>
      <Box sx={{ minWidth: 0 }}>
        <Typography variant="body2" sx={{
          color: 'text.secondary'
        }}>
          {entry.actor.displayName}
        </Typography>
        {entry.items.map((item, i) => (
          <ReportItem key={i} item={item} />
        ))}
        {entry.note && <RichHtml html={entry.note} sx={{ typography: 'body2', mt: 0.25 }} />}
      </Box>
    </Box>
  );
}

const names = (people: { displayName: string }[]) => (people.length ? people.map((p) => p.displayName).join(', ') : '–');

/** The sheet: white paper on the canvas on screen, the page itself in print. Always light. */
function Sheet({ children }: { children: ReactNode }) {
  return (
    <Box
      className="report-sheet"
      sx={{
        maxWidth: 794, // A4 at 96 dpi
        mx: 'auto',
        p: { xs: 2.5, sm: 7 },
        bgcolor: 'background.paper',
        color: 'text.primary',
        borderRadius: (t) => `${t.app.radius.card}px`,
        boxShadow: (t) => t.app.elevation.raised,
      }}
    >
      {children}
    </Box>
  );
}

/**
 * A printable record of one assignment as of today: what it is, who is on it, what it says, what
 * is attached and what happened. A document, not a screen: ink only, no chips or tinted boxes,
 * so it prints clean in black and white.
 */
export function ReportPage() {
  const { id } = useParams();
  const assignmentId = Number(id);
  const valid = Number.isInteger(assignmentId) && assignmentId > 0;
  const paper = useMemo(() => buildTheme('light'), []);

  const detail = useQuery({
    queryKey: ['assignments', 'detail', assignmentId],
    queryFn: () => assignmentsApi.detail(assignmentId),
    enabled: valid,
  });
  // Asked for only when the reader may see the files; otherwise the section is left out.
  const canReadAttachments = detail.data?.canReadAttachments === true;
  const attachments = useQuery({
    queryKey: ['attachments', assignmentId],
    queryFn: () => attachmentsApi.forAssignment(assignmentId),
    enabled: valid && canReadAttachments,
    staleTime: 30_000,
  });
  const changes = useQuery({
    queryKey: ['changes', assignmentId, 'report'],
    queryFn: () => changesApi.all(assignmentId),
    enabled: valid,
    staleTime: 30_000,
  });

  const a = detail.data;
  const unavailable = !valid || (detail.error instanceof ApiError && (detail.error.status === 404 || detail.error.status === 403));
  useDocumentTitle(a ? `Report ${formatAssignmentCode(a.code)} ${a.name}` : 'Task report');

  if (unavailable || detail.error) {
    return (
      <Box sx={{ minHeight: '100vh', bgcolor: 'background.default', px: 2, py: 1 }}>
        {unavailable ? (
          <Unavailable
            icon={LinkOffRoundedIcon}
            title="Task not available"
            message="The task doesn't exist, was deleted, or you don't have access to it."
            action={
              <Button component={Link} to="/assignments" variant="contained">
                Back to tasks
              </Button>
            }
          />
        ) : (
          <Unavailable
            icon={ErrorOutlineRoundedIcon}
            title="Couldn't load the report"
            message="Please try again."
            action={
              <Button variant="contained" onClick={() => window.location.reload()}>
                Reload
              </Button>
            }
          />
        )}
      </Box>
    );
  }

  // A query that is never run stays "pending", so attachments only hold up printing when asked for.
  const ready = a && (!canReadAttachments || !attachments.isPending) && !changes.isPending;
  const today = new Date().toLocaleDateString('en-GB', { year: 'numeric', month: 'long', day: 'numeric' });
  const files = attachments.data?.attachments ?? [];
  const entries = reportHistory(changes.data?.entries ?? []);
  const overdue = a ? deadlineText(a.dateOfExpectedCompletion, a.state).overdue : false;
  const fn = a?.position ?? null;

  return (
    <Box className="report-canvas" sx={{ minHeight: '100vh', bgcolor: 'background.default', px: { xs: 1, sm: 3 }, py: { xs: 1, sm: 3 } }}>
      {printStyles}
      <Stack
        direction="row"
        className="no-print"
        sx={{
          justifyContent: 'space-between',
          alignItems: 'center',
          maxWidth: 794,
          mx: 'auto',
          mb: { xs: 1, sm: 2 },
          px: { xs: 1, sm: 0 }
        }}>
        <Button
          size="small"
          color="inherit"
          startIcon={<ArrowBackRoundedIcon />}
          component={Link}
          to={`/assignments/${assignmentId}`}
          sx={{ color: 'text.secondary', ml: -1, fontVariantNumeric: 'tabular-nums' }}
        >
          {a ? `Task ${formatAssignmentCode(a.code)}` : 'Task'}
        </Button>
        <Button variant="contained" onClick={() => window.print()} disabled={!ready}>
          Print
        </Button>
      </Stack>

      <ThemeProvider theme={paper}>
        <Sheet>
          {!ready ? (
            <Box aria-busy="true" aria-label="Loading report">
              <Skeleton width="40%" />
              <Skeleton width="80%" height={44} />
              <Skeleton width="30%" sx={{ mb: 4 }} />
              {[0, 1, 2, 3, 4, 5].map((i) => (
                <Skeleton key={i} width={`${60 + ((i * 7) % 30)}%`} />
              ))}
            </Box>
          ) : (
            <>
              <Box component="header">
                <Typography
                  variant="body2"
                  sx={{
                    color: 'text.secondary',
                    fontVariantNumeric: 'tabular-nums'
                  }}>
                  Task report · {formatAssignmentCode(a.code)}
                </Typography>
                <Typography variant="h3" component="h1" sx={{ mt: 0.5, overflowWrap: 'anywhere' }}>
                  {a.name}
                </Typography>
                <Typography
                  variant="body2"
                  sx={{
                    color: 'text.secondary',
                    mt: 0.75
                  }}>
                  As of {today}
                </Typography>
              </Box>

              <Section title="Details">
                <Facts
                  rows={[
                    ['State', overdue ? `${assignmentStateLabel(a)}, overdue` : assignmentStateLabel(a)],
                    ['Progress', `${a.percentFinished} %`],
                    ['Deadline', formatDate(a.dateOfExpectedCompletion)],
                    ['Start', formatDate(a.dateStarted)],
                    ...(a.dateClosed ? [[closedFactLabel(a.state), formatDate(a.dateClosed)] as [string, ReactNode]] : []),
                    ['Category', a.category?.name ?? '–'],
                    ...(fn ? [['Responsible', [fn.abbreviation, fn.positionName].filter(Boolean).join(' – ')] as [string, ReactNode]] : []),
                    [
                      'Department: sections',
                      departmentSectionLines(a).map((line) => (
                        <Box component="span" key={line} sx={{ display: 'block' }}>
                          {line}
                        </Box>
                      )),
                    ],
                    ...(a.tags.length ? [['Tags', a.tags.map((t) => t.name).join(', ')] as [string, ReactNode]] : []),
                  ]}
                />
              </Section>

              <Section title="People">
                <Facts
                  rows={[
                    ['Solver', names(a.solverList)],
                    ['Coworker', names(a.coworkers)],
                    ['Informed', names(a.informed)],
                  ]}
                />
              </Section>

              <Section title="Description">
                {a.description ? (
                  <RichHtml html={a.description} sx={{ typography: 'body2' }} />
                ) : (
                  <None>Bez popisu.</None>
                )}
              </Section>

              {/* Someone who can read the assignment but not its documents gets no attachments
                  section, here as on the detail page. */}
              {canReadAttachments && (
                <Section title={`Attachments (${files.length})`}>
                  {attachments.error ? (
                    <None>Couldn't load the attachments.</None>
                  ) : files.length === 0 ? (
                    <None>No attachments.</None>
                  ) : (
                    <Rows>
                      {files.map((f) => (
                        <Box component="li" key={f.id} className="report-row" sx={{ py: 0.75 }}>
                          <Typography variant="body2" sx={{ fontWeight: 500, overflowWrap: 'anywhere' }}>
                            {f.safeFileName}
                          </Typography>
                          <Typography variant="caption" sx={{
                            color: 'text.secondary'
                          }}>
                            {f.authorCommonName} · {formatDate(f.dateInserted)}
                          </Typography>
                        </Box>
                      ))}
                    </Rows>
                  )}
                </Section>
              )}

              <Section title={`History (${entries.length})`}>
                {changes.error ? (
                  <None>Couldn't load the history.</None>
                ) : entries.length === 0 ? (
                  <None>No entries.</None>
                ) : (
                  <Rows>
                    {entries.map((c) => (
                      <ReportEntry key={c.correlationId} entry={c} />
                    ))}
                  </Rows>
                )}
              </Section>
            </>
          )}
        </Sheet>
      </ThemeProvider>
    </Box>
  );
}
