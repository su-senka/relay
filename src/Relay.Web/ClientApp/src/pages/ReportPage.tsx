import { useMemo } from 'react';
import PrintIcon from '@mui/icons-material/Print';
import ArrowBackIcon from '@mui/icons-material/ArrowBack';
import {
  Box,
  Button,
  Chip,
  CircularProgress,
  GlobalStyles,
  Stack,
  ThemeProvider,
  Typography,
} from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useParams } from 'react-router';
import { assignmentsApi } from '../api/clients/assignments';
import { attachmentsApi } from '../api/clients/attachments';
import { changesApi, HISTORY_MAX_TAKE } from '../api/clients/changes';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { formatAssignmentCode, formatDate, formatDateTime, priorityLabels, stateLabels } from '../lib/format';
import { summarizeHistoryKinds } from '../lib/historyLabels';
import { safeHtml } from '../lib/sanitize';
import { buildTheme } from '../theme';

const PRINT_STYLES = (
  <GlobalStyles
    styles={{
      '@media print': {
        '.no-print': { display: 'none !important' },
        body: { background: 'white !important' },
      },
    }}
  />
);

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <Box sx={{ mb: 3 }}>
      <Typography
        variant="h6"
        sx={{ color: 'primary.main', borderBottom: 1, borderColor: 'divider', pb: 0.5, mb: 1.5 }}
      >
        {title}
      </Typography>
      {children}
    </Box>
  );
}

function InfoRow({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <Stack direction="row" spacing={2} sx={{ mb: 0.75 }}>
      <Typography
        variant="body2"
        color="text.secondary"
        sx={{ minWidth: 180, flexShrink: 0, fontWeight: 500 }}
      >
        {label}:
      </Typography>
      <Typography variant="body2" component="div">
        {children}
      </Typography>
    </Stack>
  );
}

function PeopleChips({ people }: { people: { displayName: string }[] }) {
  if (!people.length) return <Typography variant="body2" color="text.secondary">–</Typography>;
  return (
    <Stack direction="row" flexWrap="wrap" gap={0.5}>
      {people.map((p) => (
        <Chip key={p.displayName} label={p.displayName} size="small" sx={{ bgcolor: '#e3f2fd', color: '#1565c0' }} />
      ))}
    </Stack>
  );
}


export function ReportPage() {
  const { id } = useParams();
  const assignmentId = Number(id);
  
  
  const lightTheme = useMemo(() => buildTheme('light'), []);

  const detail = useQuery({
    queryKey: ['assignments', 'detail', assignmentId],
    queryFn: () => assignmentsApi.detail(assignmentId),
    enabled: Number.isInteger(assignmentId) && assignmentId > 0,
  });

  const attachments = useQuery({
    queryKey: ['attachments', assignmentId],
    queryFn: () => attachmentsApi.forAssignment(assignmentId),
    enabled: Number.isInteger(assignmentId) && assignmentId > 0,
    staleTime: 30_000,
  });

  const changes = useQuery({
    queryKey: ['changes', assignmentId, 'report'],
    
    queryFn: () => changesApi.history(assignmentId, { take: HISTORY_MAX_TAKE }),
    enabled: Number.isInteger(assignmentId) && assignmentId > 0,
    staleTime: 30_000,
  });

  useDocumentTitle(detail.data ? `Report č. ${formatAssignmentCode(detail.data.code)}` : 'Report úkolu');

  if (detail.isPending || attachments.isPending || changes.isPending) {
    return (
      <ThemeProvider theme={lightTheme}>
        <Box
          sx={{
            display: 'flex',
            justifyContent: 'center',
            alignItems: 'center',
            minHeight: '80vh',
            bgcolor: 'background.default',
          }}
        >
          <CircularProgress />
        </Box>
      </ThemeProvider>
    );
  }

  const assignment = detail.data;
  if (!assignment) return null;

  const today = new Date().toLocaleDateString('cs-CZ', { year: 'numeric', month: 'long', day: 'numeric' });
  const allAttachments = attachments.data?.attachments ?? [];
  const allChanges = changes.data?.entries ?? [];
  
  
  const historyTruncated = changes.data?.hasMore ?? false;

  return (
    <ThemeProvider theme={lightTheme}>
      {PRINT_STYLES}
      <Box
        sx={{
          maxWidth: 860,
          mx: 'auto',
          px: { xs: 2, sm: 4 },
          py: 4,
          bgcolor: 'background.default',
          color: 'text.primary',
          minHeight: '100vh',
        }}
      >
        <Stack direction="row" spacing={1} className="no-print" sx={{ mb: 3 }}>
          <Button size="small" startIcon={<ArrowBackIcon />} onClick={() => window.history.back()}>
            Zpět
          </Button>
          <Button
            size="small"
            variant="outlined"
            startIcon={<PrintIcon />}
            onClick={() => window.print()}
          >
            Tisknout
          </Button>
        </Stack>

        <Box sx={{ textAlign: 'center', mb: 5 }}>
          <Typography variant="h4" fontWeight="bold" gutterBottom>
            Report úkolu č. {formatAssignmentCode(assignment.code)}
          </Typography>
          <Typography variant="subtitle1" color="text.secondary">
            K datu {today}
          </Typography>
          <Typography variant="h6" sx={{ mt: 1 }}>
            {assignment.name}
          </Typography>
        </Box>

        <Section title="Základní informace">
          <InfoRow label="Stav">{stateLabels[assignment.state]}</InfoRow>
          <InfoRow label="Priorita">{priorityLabels[assignment.priority]}</InfoRow>
          <InfoRow label="Kategorie">{assignment.category?.catName ?? '–'}</InfoRow>
          {assignment.owner && (
            <InfoRow label="Funkce zadavatele">
              {assignment.owner.abbreviation} — {assignment.owner.fullName}
            </InfoRow>
          )}
          <InfoRow label="Datum zahájení">{formatDate(assignment.dateStarted)}</InfoRow>
          <InfoRow label="Termín splnění">{formatDate(assignment.dateOfExpectedCompletion)}</InfoRow>
          {assignment.dateClosed && (
            <InfoRow label="Datum uzavření">{formatDate(assignment.dateClosed)}</InfoRow>
          )}
          <InfoRow label="Procentuální plnění">{assignment.percentFinished} %</InfoRow>
          {assignment.sections.length > 0 && (
            <InfoRow label="Celky">{assignment.sections.map((c) => c.milName).join(', ')}</InfoRow>
          )}
          {assignment.tags.length > 0 && (
            <InfoRow label="Štítky">{assignment.tags.map((t) => t.name).join(', ')}</InfoRow>
          )}
        </Section>

        <Section title="Řešitelé">
          <PeopleChips people={assignment.solverList} />
        </Section>

        <Section title="Součinnost">
          <PeopleChips people={assignment.coworkers} />
        </Section>

        <Section title="Informovaní">
          <PeopleChips people={assignment.informed} />
        </Section>

        <Section title="Znění úkolu">
          {assignment.description ? (
            <Box
              sx={{
                '& p': { margin: '0 0 0.4em' },
                '& p:last-child': { marginBottom: 0 },
                '& ul, & ol': { paddingLeft: '1.5em', margin: '0 0 0.4em' },
              }}
              dangerouslySetInnerHTML={{ __html: safeHtml(assignment.description) }}
            />
          ) : (
            <Typography variant="body2" color="text.secondary" fontStyle="italic">
              Bez popisu
            </Typography>
          )}
        </Section>

        <Section title={`Přílohy (${allAttachments.length})`}>
          {allAttachments.length === 0 ? (
            <Typography variant="body2" color="text.secondary" fontStyle="italic">
              Žádné přílohy
            </Typography>
          ) : (
            <Stack spacing={0.75}>
              {allAttachments.map((a) => (
                <Box
                  key={a.id}
                  sx={{ background: '#f5f5f5', borderRadius: 1, px: 1.5, py: 0.75 }}
                >
                  <Typography variant="body2" fontWeight={500}>
                    {a.safeFileName}
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    Vložil: {a.authorCommonName} — {formatDate(a.dateInserted)}
                  </Typography>
                </Box>
              ))}
            </Stack>
          )}
        </Section>

        <Section title={`Průběh (${allChanges.length}${historyTruncated ? '+' : ''})`}>
          {allChanges.length === 0 ? (
            <Typography variant="body2" color="text.secondary" fontStyle="italic">
              Žádné záznamy
            </Typography>
          ) : (
            <Stack spacing={0.75}>
              {allChanges.map((c) => (
                <Box
                  key={c.correlationId}
                  sx={{ background: '#f5f5f5', borderRadius: 1, px: 1.5, py: 0.75 }}
                >
                  <Typography variant="body2">
                    <strong>{formatDateTime(c.occurredAtUtc)}</strong>
                    {' — '}
                    {c.actor.displayName}
                    {` (${summarizeHistoryKinds(c.items.map((i) => i.kind))})`}
                  </Typography>
                  {c.note && (
                    <Box
                      sx={{ mt: 0.25, '& p': { margin: 0 } }}
                      dangerouslySetInnerHTML={{ __html: safeHtml(c.note) }}
                    />
                  )}
                </Box>
              ))}
            </Stack>
          )}
          {historyTruncated && (
            <Typography variant="body2" color="text.secondary" fontStyle="italic" sx={{ mt: 0.75 }}>
              Zobrazeno posledních {allChanges.length} záznamů — starší změny nejsou v reportu zahrnuty.
            </Typography>
          )}
        </Section>
      </Box>
    </ThemeProvider>
  );
}
