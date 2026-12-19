import WarningAmberIcon from '@mui/icons-material/WarningAmber';
import {
  Box,
  Card,
  CardContent,
  Divider,
  Grid,
  Link as MuiLink,
  Paper,
  Stack,
  Typography,
} from '@mui/material';
import { useQueries, useQuery } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router';
import { assignmentsApi } from '../api/clients/assignments';
import { sectionsApi } from '../api/clients/sections';
import { AssignmentStateFilter } from '../api/contracts';
import { SectionStatCard } from '../components/SectionStatCard';
import { HBar } from '../components/HBar';
import { TrendChart } from '../components/TrendChart';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { useUser } from '../auth/useUser';
import { useChosenDepartment } from '../context/department';
import { useSelectedYear } from '../context/year';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { daysLate, formatAssignmentCode } from '../lib/format';

const personalCards = [
  { key: 'totalOngoing', label: 'Probíhající', color: 'info.main' },
  { key: 'totalOverdue', label: 'Po termínu', color: 'error.main' },
  { key: 'totalCompleted', label: 'Splněné', color: 'success.main' },
  { key: 'totalCount', label: 'Celkem', color: 'text.primary' },
] as const;



const statusRows = [
  { key: 'ongoing', label: 'Probíhá', filter: AssignmentStateFilter.Ongoing, color: 'info.main' },
  { key: 'review', label: 'Ke kontrole', filter: AssignmentStateFilter.InReview, color: 'warning.main' },
  { key: 'overdue', label: 'Po termínu', filter: AssignmentStateFilter.Overdue, color: 'error.main' },
  { key: 'completed', label: 'Splněné', filter: AssignmentStateFilter.Completed, color: 'success.main' },
  { key: 'canceled', label: 'Zrušené', filter: AssignmentStateFilter.Canceled, color: 'text.disabled' },
] as const;

export function DashboardPage() {
  const { data: user } = useUser();
  const { data: department } = useChosenDepartment();
  const { year } = useSelectedYear();
  const navigate = useNavigate();
  useDocumentTitle('Dashboard');

  const counts = useQuery({
    queryKey: ['assignments', 'personal-counts'],
    queryFn: assignmentsApi.personalCounts,
  });

  
  const statusQueries = useQueries({
    queries: statusRows.map((row) => ({
      queryKey: ['assignments', 'status-count', 'dashboard', department?.id, year, row.key],
      queryFn: () =>
        assignmentsApi
          .list({
            isGlobalSearch: false,
            departmentId: department!.id,
            year,
            skip: 0,
            take: 1,
            code: '',
            name: '',
            states: [row.filter],
            solver: null,
            categories: [],
            sections: [],
            tagIds: [],
          })
          .then((r) => r.count),
      enabled: department !== undefined,
      staleTime: 5 * 60_000,
    })),
  });

  const statusCounts = statusRows.map((row, i) => ({ ...row, count: statusQueries[i]?.data ?? 0 }));
  const statusMax = Math.max(1, ...statusCounts.map((s) => s.count));
  const statusPending = statusQueries.some((q) => q.isPending);
  const overdueCount = statusCounts.find((s) => s.key === 'overdue')?.count ?? 0;

  const statistics = useQuery({
    queryKey: ['sections', 'statistics', department?.id, year],
    queryFn: () =>
      sectionsApi.statistics({ year, departmentId: department!.id, sectionIds: [], returnAllSections: true }),
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });

  
  const overdue = useQuery({
    queryKey: ['assignments', 'late', department?.id, year, 'dashboard'],
    queryFn: () =>
      assignmentsApi.lateAssignments({ year, departmentId: department!.id, sectionId: 0, pageNumber: 1, pageSize: 5 }),
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });

  
  const trend = useQuery({
    queryKey: ['assignments', 'completion-trend', department?.id, year],
    queryFn: () => assignmentsApi.completionTrend(department!.id, year),
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });
  const trendTotal = trend.data?.months.reduce((sum, m) => sum + m.completed, 0) ?? 0;

  const sections = statistics.data?.sectionList ?? [];
  const completionBySection = [...sections]
    .map((c) => ({
      id: c.id,
      name: c.name,
      rate: c.totalAssignments > 0 ? Math.round((c.totalCompletedCount / c.totalAssignments) * 100) : 0,
      total: c.totalAssignments,
    }))
    .filter((c) => c.total > 0)
    .sort((a, b) => b.rate - a.rate);

  return (
    <>
      <PageHeader
        title={`Vítejte, ${user?.name ?? ''}`}
        subtitle="Souhrn vašich úkolů napříč všemi rolemi."
      />

      <QueryStateGate isPending={counts.isPending} error={counts.error}>
        <Grid container spacing={2} sx={{ mb: 4 }}>
          {personalCards.map((card) => (
            <Grid key={card.key} size={{ xs: 6, md: 3 }}>
              <Card variant="outlined">
                <CardContent>
                  <Typography variant="h3" sx={{ color: card.color }}>
                    {counts.data?.[card.key] ?? 0}
                  </Typography>
                  <Typography color="text.secondary">{card.label}</Typography>
                </CardContent>
              </Card>
            </Grid>
          ))}
        </Grid>
      </QueryStateGate>

      <Divider sx={{ mb: 3 }} />

      <Typography variant="h6" sx={{ mb: 2 }}>
        Přehled útvaru — {year}
      </Typography>

      <Grid container spacing={2} sx={{ mb: 4 }}>
        {}
        <Grid size={{ xs: 12, md: 7 }}>
          <Paper variant="outlined" sx={{ p: 2.5, height: '100%' }}>
            <Typography variant="subtitle1" sx={{ mb: 2 }}>
              Stav úkolů
            </Typography>
            <QueryStateGate isPending={statusPending} error={null}>
              <Stack spacing={1.5}>
                {statusCounts.map((s) => (
                  <HBar
                    key={s.key}
                    label={s.label}
                    value={s.count}
                    max={statusMax}
                    color={s.color}
                    trailing={s.count}
                    onClick={() => navigate(`/assignments?s=${s.filter}`)}
                  />
                ))}
              </Stack>
            </QueryStateGate>
          </Paper>
        </Grid>

        {}
        <Grid size={{ xs: 12, md: 5 }}>
          <Paper variant="outlined" sx={{ p: 2.5, height: '100%' }}>
            <Stack direction="row" alignItems="center" spacing={1} sx={{ mb: 1 }}>
              <WarningAmberIcon color="error" fontSize="small" />
              <Typography variant="subtitle1">Po termínu</Typography>
            </Stack>
            <Stack direction="row" alignItems="baseline" spacing={1} sx={{ mb: 1.5 }}>
              <Typography variant="h3" sx={{ color: 'error.main', lineHeight: 1 }}>
                {overdueCount}
              </Typography>
              <MuiLink
                component={Link}
                to={`/assignments?s=${AssignmentStateFilter.Overdue}`}
                variant="body2"
                underline="hover"
              >
                Zobrazit vše
              </MuiLink>
            </Stack>
            <QueryStateGate isPending={overdue.isPending} error={overdue.error}>
              {(overdue.data?.lateAssignments.length ?? 0) === 0 ? (
                <Typography variant="body2" color="text.secondary">
                  Žádné úkoly po termínu.
                </Typography>
              ) : (
                <Stack divider={<Divider flexItem />} spacing={0.75}>
                  {overdue.data?.lateAssignments.map((a) => (
                    <Box
                      key={a.id}
                      onClick={() => navigate(`/assignments/${a.id}`)}
                      sx={{ cursor: 'pointer', '&:hover': { color: 'primary.main' } }}
                    >
                      <Typography variant="body2" noWrap>
                        <strong>{formatAssignmentCode(a.code)}</strong> — {a.name}
                      </Typography>
                      <Typography variant="caption" color="error.main">
                        {daysLate(a.dateOfExpectedCompletion)} dní po termínu
                      </Typography>
                    </Box>
                  ))}
                </Stack>
              )}
            </QueryStateGate>
          </Paper>
        </Grid>
      </Grid>

      {}
      <Paper variant="outlined" sx={{ p: 2.5, mb: 4 }}>
        <Stack direction="row" alignItems="baseline" justifyContent="space-between" sx={{ mb: 2 }}>
          <Typography variant="subtitle1">Splněné úkoly v čase</Typography>
          <Typography variant="body2" color="text.secondary">
            {trendTotal} za rok {year}
          </Typography>
        </Stack>
        <QueryStateGate isPending={trend.isPending} error={trend.error}>
          {trendTotal === 0 ? (
            <Typography variant="body2" color="text.secondary">
              V tomto roce zatím nebyly splněny žádné úkoly.
            </Typography>
          ) : (
            <TrendChart data={trend.data?.months ?? []} />
          )}
        </QueryStateGate>
      </Paper>

      {}
      {completionBySection.length > 0 && (
        <Paper variant="outlined" sx={{ p: 2.5, mb: 4 }}>
          <Typography variant="subtitle1" sx={{ mb: 2 }}>
            Plnění po celcích
          </Typography>
          <Stack spacing={1.5}>
            {completionBySection.map((c) => (
              <HBar
                key={c.id}
                label={<span title={c.name}>{c.name}</span>}
                value={c.rate}
                max={100}
                color="primary.main"
                trailing={`${c.rate} %`}
                onClick={() => navigate(`/assignments?ctr=${c.id}`)}
              />
            ))}
          </Stack>
        </Paper>
      )}

      <Typography variant="h6" sx={{ mb: 2 }}>
        Statistiky útvarů — {year}
      </Typography>

      <QueryStateGate isPending={statistics.isPending} error={statistics.error}>
        <Grid container spacing={2}>
          {sections.map((section) => (
            <Grid key={section.id} size={{ xs: 12, sm: 6, md: 4, lg: 3 }}>
              <SectionStatCard
                section={section}
                selected={false}
                onClick={() => navigate(`/assignments?ctr=${section.id}`)}
              />
            </Grid>
          ))}
        </Grid>
      </QueryStateGate>
    </>
  );
}
