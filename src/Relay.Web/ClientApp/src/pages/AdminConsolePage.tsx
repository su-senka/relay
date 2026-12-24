import type { ReactNode } from 'react';
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded';
import BlockRoundedIcon from '@mui/icons-material/BlockRounded';
import ChevronRightRoundedIcon from '@mui/icons-material/ChevronRightRounded';
import OpenInNewRoundedIcon from '@mui/icons-material/OpenInNewRounded';
import { alpha, Box, Button, ButtonBase, Stack, Typography, useMediaQuery, useTheme } from '@mui/material';
import { Link, useSearchParams } from 'react-router';
import { useUser } from '../auth/useUser';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { Surface } from '../components/Surface';
import { Unavailable } from '../components/Unavailable';
import { useChosenDepartment } from '../context/department';
import { useToast } from '../context/toast';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useViewportFill } from '../hooks/useViewportFill';
import { useIsDepartmentAdmin } from '../hooks/useIsDepartmentAdmin';
import { PersonSearchPanel } from './admin/PersonSearchPanel';
import { EmailSettingsPanel } from './admin/EmailSettingsPanel';
import { NotificationSwitchesPanel } from './admin/NotificationSwitchesPanel';
import { ManualPanel } from './admin/ManualPanel';
import { DepartmentsAdminPanel } from './admin/DepartmentsAdminPanel';
import { CategoriesPanel } from './admin/CategoriesPanel';
import { SectionsPanel } from './admin/SectionsPanel';
import { TeamsPanel } from './admin/TeamsPanel';
import { PositionsPanel } from './admin/PositionsPanel';
import { AttachmentsPanel } from './admin/AttachmentsPanel';
import { ReservationsPanel } from './admin/ReservationsPanel';
import { TransferPanel } from './admin/TransferPanel';
import { DepartmentAdminsPanel } from './admin/DepartmentAdminsPanel';
import { DepartmentMembersPanel } from './admin/DepartmentMembersPanel';
import { visuallyHidden } from '../lib/a11y';

const departmentPanels = [
  { key: 'categories', label: 'Categories' },
  { key: 'sections', label: 'Sections' },
  { key: 'managers', label: 'Positions' },
  { key: 'teams', label: 'Teams' },
  { key: 'reservations', label: 'Number reservations' },
  { key: 'transfer', label: 'Year transfer' },
  { key: 'attachments', label: 'Attachments' },
  { key: 'members', label: 'Members' },
  { key: 'admins', label: 'Department admins' },
] as const;

const appPanels = [
  { key: 'departments', label: 'Departments' },
  { key: 'person', label: 'Find a person' },
  { key: 'email', label: 'Emails' },
  { key: 'notifications', label: 'Notifications' },
  { key: 'appAttachments', label: 'Attachments' },
  { key: 'manual', label: 'Manual' },
] as const;

type PanelKey = (typeof departmentPanels)[number]['key'] | (typeof appPanels)[number]['key'];

interface PanelGroup {
  label: string;
  panels: readonly { key: PanelKey; label: string }[];
  /** The background-jobs dashboard: a separate tool, opened in a new tab. */
  jobsLink?: boolean;
}

const rowSx = {
  width: '100%',
  justifyContent: 'space-between',
  textAlign: 'left',
  gap: 1,
  px: 1.5,
  py: 1,
  borderRadius: 1.25,
  typography: 'body2',
  color: 'text.primary',
  transition: (t: { app: { easing: string } }) => `background-color .14s ${t.app.easing}`,
  '&:hover': { bgcolor: 'action.hover' },
} as const;

function JobsLink({ sx }: { sx?: object }) {
  return (
    <ButtonBase component="a" href="/hangfire" target="_blank" rel="noopener noreferrer" sx={{ ...rowSx, ...sx }}>
      <span>
        Background jobs
        <Box component="span" sx={visuallyHidden}>
          {' '}
          (opens in a new tab)
        </Box>
      </span>
      <OpenInNewRoundedIcon aria-hidden sx={{ fontSize: 16, color: 'text.secondary' }} />
    </ButtonBase>
  );
}


/** Desktop: the panel list beside the content. Plain text; the chosen one neutral, never a hue. */
function Sidebar({ groups, current }: { groups: PanelGroup[]; current: PanelKey }) {
  // Both groups are twelve rows: on a short window the list alone made the page scroll, so it
  // ends where the window ends and scrolls itself.
  const fill = useViewportFill<HTMLElement>(true, { minRem: 0 });
  return (
    <Box
      component="nav"
      ref={fill.ref}
      aria-label="Admin areas"
      sx={{
        width: 220,
        flexShrink: 0,
        position: 'sticky',
        top: 88,
        ...(fill.room !== null && { maxHeight: `${fill.room}px`, overflowY: 'auto', overscrollBehavior: 'contain' }),
      }}
    >
      {groups.map((g, i) => (
        <Box key={g.label} sx={{ mt: i > 0 ? 3 : 0 }}>
          <Typography
            variant="overline"
            component="h2"
            sx={{
              color: 'text.secondary',
              display: 'block',
              px: 1.5,
              mb: 0.5
            }}>
            {g.label}
          </Typography>
          <Stack component="ul" spacing={0.25} sx={{ listStyle: 'none', m: 0, p: 0 }}>
            {g.panels.map((s) => {
              const selected = s.key === current;
              return (
                <li key={s.key}>
                  <ButtonBase
                    component={Link}
                    to={{ search: `?s=${s.key}` }}
                    aria-current={selected ? 'page' : undefined}
                    sx={{
                      ...rowSx,
                      fontWeight: selected ? 600 : 400,
                      bgcolor: selected ? (t) => alpha(t.palette.text.primary, 0.08) : undefined,
                      '&:hover': { bgcolor: (t) => alpha(t.palette.text.primary, selected ? 0.1 : 0.04) },
                    }}
                  >
                    {s.label}
                  </ButtonBase>
                </li>
              );
            })}
            {g.jobsLink && (
              <li>
                <JobsLink />
              </li>
            )}
          </Stack>
        </Box>
      ))}
    </Box>
  );
}

/** Phone: the iOS Settings pattern, a grouped list that leads into one panel at a time. */
function PanelList({ groups }: { groups: PanelGroup[] }) {
  return (
    <Stack component="nav" aria-label="Admin areas" spacing={3}>
      {groups.map((g) => (
        <Box key={g.label}>
          <Typography
            variant="overline"
            component="h2"
            sx={{
              color: 'text.secondary',
              display: 'block',
              px: 2,
              mb: 0.75
            }}>
            {g.label}
          </Typography>
          <Surface padding={0}>
            <Box component="ul" sx={{ listStyle: 'none', m: 0, p: 0, '& > li + li': { borderTop: 1, borderColor: 'divider' } }}>
              {g.panels.map((s) => (
                <li key={s.key}>
                  <ButtonBase component={Link} to={{ search: `?s=${s.key}` }} sx={{ ...rowSx, borderRadius: 0, px: 2, py: 1.5, typography: 'body1' }}>
                    {s.label}
                    <ChevronRightRoundedIcon aria-hidden sx={{ color: 'text.secondary' }} />
                  </ButtonBase>
                </li>
              ))}
              {g.jobsLink && (
                <li>
                  <JobsLink sx={{ borderRadius: 0, px: 2, py: 1.5, typography: 'body1' }} />
                </li>
              )}
            </Box>
          </Surface>
        </Box>
      ))}
    </Stack>
  );
}

/**
 * Admin: department settings for department admins, app settings for super-admins. The chosen panel lives
 * in the URL (`?s=`), so reload, back and a shared link all land on it.
 */
export function AdminConsolePage() {
  const theme = useTheme();
  const wide = useMediaQuery(theme.breakpoints.up('md'));
  const { data: department, isPending: departmentPending } = useChosenDepartment();
  const { data: user } = useUser();
  const isAdmin = useIsDepartmentAdmin();
  const notify = useToast();
  const [params] = useSearchParams();

  const showDepartment = isAdmin.data === true && department !== undefined;
  const showApp = user?.isSuperAdmin === true;
  const groups: PanelGroup[] = [
    ...(showDepartment && department ? [{ label: `Department ${department.abbreviation || department.code}`, panels: departmentPanels }] : []),
    ...(showApp ? [{ label: 'App', panels: appPanels, jobsLink: true }] : []),
  ];
  const allowed = groups.flatMap((g) => g.panels);
  const requested = allowed.find((s) => s.key === params.get('s'));
  // Wide: always a panel, the first by default. Narrow: no panel means the list.
  const current = requested ?? (wide ? allowed[0] : undefined);

  useDocumentTitle(current ? `${current.label} – Admin` : 'Admin');

  let content: ReactNode = null;
  if (current && department && showDepartment) {
    switch (current.key) {
      case 'categories': content = <CategoriesPanel departmentId={department.id} notify={notify} />; break;
      case 'sections': content = <SectionsPanel departmentId={department.id} notify={notify} />; break;
      case 'managers': content = <PositionsPanel departmentId={department.id} notify={notify} />; break;
      case 'teams': content = <TeamsPanel departmentId={department.id} />; break;
      case 'reservations': content = <ReservationsPanel departmentId={department.id} notify={notify} />; break;
      case 'transfer': content = <TransferPanel departmentId={department.id} notify={notify} />; break;
      case 'attachments': content = <AttachmentsPanel mode="department" departmentId={department.id} notify={notify} />; break;
      case 'members': content = <DepartmentMembersPanel notify={notify} />; break;
      case 'admins': content = <DepartmentAdminsPanel notify={notify} />; break;
    }
  }
  if (current?.key === 'departments' && showApp) content = <DepartmentsAdminPanel notify={notify} />;
  if (current?.key === 'person' && showApp) content = <PersonSearchPanel />;
  if (current?.key === 'appAttachments' && showApp) content = <AttachmentsPanel mode="app" notify={notify} />;
  if (current?.key === 'email' && showApp) content = <EmailSettingsPanel notify={notify} />;
  if (current?.key === 'notifications' && showApp) content = <NotificationSwitchesPanel notify={notify} />;
  if (current?.key === 'manual' && showApp) content = <ManualPanel notify={notify} />;

  return (
    <QueryStateGate isPending={departmentPending || isAdmin.isPending} error={isAdmin.error}>
      {groups.length === 0 ? (
        <Unavailable
          icon={BlockRoundedIcon}
          title="You don't have access here"
          message="Only department admins and app admins see Admin."
          action={
            <Button component={Link} to="/" variant="contained">
              Go to the home page
            </Button>
          }
        />
      ) : wide ? (
        <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
          <PageHeader title="Admin" subtitle={showDepartment && department ? `${department.departmentName} (${department.code})` : 'App'} />
          <Stack direction="row" spacing={4} sx={{
            alignItems: 'flex-start'
          }}>
            <Sidebar groups={groups} current={current!.key} />
            <Box sx={{ flexGrow: 1, minWidth: 0 }}>{content}</Box>
          </Stack>
        </Box>
      ) : current ? (
        <Box>
          <Button
            size="small"
            color="inherit"
            startIcon={<ArrowBackRoundedIcon />}
            component={Link}
            to={{ search: '' }}
            sx={{ color: 'text.secondary', ml: -1, mb: 1 }}
          >
            Admin
          </Button>
          {content}
        </Box>
      ) : (
        <>
          <PageHeader title="Admin" subtitle={showDepartment && department ? `${department.departmentName} (${department.code})` : 'App'} />
          <PanelList groups={groups} />
        </>
      )}
    </QueryStateGate>
  );
}
