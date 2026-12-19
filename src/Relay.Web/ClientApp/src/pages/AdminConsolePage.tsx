import { useState } from 'react';
import AdminPanelSettingsIcon from '@mui/icons-material/AdminPanelSettings';
import ApartmentIcon from '@mui/icons-material/Apartment';
import ArchiveIcon from '@mui/icons-material/Archive';
import CategoryIcon from '@mui/icons-material/Category';
import HomeWorkIcon from '@mui/icons-material/HomeWork';
import PinIcon from '@mui/icons-material/Pin';
import SupervisorAccountIcon from '@mui/icons-material/SupervisorAccount';
import TimelineIcon from '@mui/icons-material/Timeline';
import {
  Alert,
  Box,
  Button,
  Divider,
  List,
  ListItemButton,
  ListItemIcon,
  ListItemText,
  ListSubheader,
  Paper,
  Snackbar,
  Stack,
  Tab,
  Tabs,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import { useUser } from '../auth/useUser';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { useIsDepartmentAdmin } from '../hooks/useIsDepartmentAdmin';
import { useChosenDepartment } from '../context/department';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { DepartmentsAdminPanel } from './admin/DepartmentsAdminPanel';
import {
  CategoriesPanel,
  SectionsPanel,
  PositionsPanel,
  ReservationsPanel,
  TransferPanel,
  DepartmentAdminsPanel,
} from './admin/departmentPanels';

const departmentPanelDefs = [
  { key: 'categories', label: 'Kategorie', icon: <CategoryIcon fontSize="small" /> },
  { key: 'sections', label: 'Celky', icon: <HomeWorkIcon fontSize="small" /> },
  { key: 'managers', label: 'Funkcionáři', icon: <SupervisorAccountIcon fontSize="small" /> },
  { key: 'reservations', label: 'Rezervace čísel', icon: <PinIcon fontSize="small" /> },
  { key: 'transfer', label: 'Přesun', icon: <ArchiveIcon fontSize="small" /> },
  { key: 'admins', label: 'Správa adminů', icon: <AdminPanelSettingsIcon fontSize="small" /> },
] as const;

const appPanelDefs = [{ key: 'departments', label: 'Útvary', icon: <ApartmentIcon fontSize="small" /> }] as const;

type PanelKey = (typeof departmentPanelDefs)[number]['key'] | (typeof appPanelDefs)[number]['key'];

function NavList({
  showDepartmentGroup,
  showAppGroup,
  departmentCode,
  panel,
  onSelect,
}: {
  showDepartmentGroup: boolean;
  showAppGroup: boolean;
  departmentCode: number | undefined;
  panel: PanelKey;
  onSelect: (key: PanelKey) => void;
}) {
  return (
    <List dense sx={{ py: 0 }}>
      {showDepartmentGroup && (
        <>
          <ListSubheader sx={{ lineHeight: '36px' }}>{`Útvar ${departmentCode ?? ''}`}</ListSubheader>
          {departmentPanelDefs.map((s) => (
            <ListItemButton key={s.key} selected={panel === s.key} onClick={() => onSelect(s.key)}>
              <ListItemIcon sx={{ minWidth: 36 }}>{s.icon}</ListItemIcon>
              <ListItemText primary={s.label} />
            </ListItemButton>
          ))}
        </>
      )}
      {showDepartmentGroup && showAppGroup && <Divider sx={{ my: 1 }} />}
      {showAppGroup && (
        <>
          <ListSubheader sx={{ lineHeight: '36px' }}>Aplikace</ListSubheader>
          {appPanelDefs.map((s) => (
            <ListItemButton key={s.key} selected={panel === s.key} onClick={() => onSelect(s.key)}>
              <ListItemIcon sx={{ minWidth: 36 }}>{s.icon}</ListItemIcon>
              <ListItemText primary={s.label} />
            </ListItemButton>
          ))}
        </>
      )}
    </List>
  );
}


export function AdminConsolePage() {
  const theme = useTheme();
  const isDesktop = useMediaQuery(theme.breakpoints.up('md'));
  const { data: department, isPending: departmentPending } = useChosenDepartment();
  const { data: user } = useUser();
  useDocumentTitle('Správa');
  const isAdmin = useIsDepartmentAdmin();

  const showDepartmentGroup = isAdmin.data === true && department !== undefined;
  const showAppGroup = user?.isSuperAdmin === true;
  const allPanels = [...(showDepartmentGroup ? departmentPanelDefs : []), ...(showAppGroup ? appPanelDefs : [])];

  const [panel, setPanel] = useState<PanelKey>('categories');
  const [snackbar, setSnackbar] = useState<string | null>(null);

  return (
    <>
      <PageHeader
        title="Správa"
        subtitle={
          [showDepartmentGroup && department ? `Útvar ${department.code} (${department.departmentName})` : null, showAppGroup ? 'Aplikace' : null]
            .filter(Boolean)
            .join(' · ') || undefined
        }
        actions={
          user?.isSuperAdmin === true && (
            <Button
              component="a"
              href="/hangfire"
              target="_blank"
              rel="noopener noreferrer"
              variant="outlined"
              size="small"
              startIcon={<TimelineIcon />}
            >
              Přehled úloh
            </Button>
          )
        }
      />

      <QueryStateGate isPending={departmentPending || isAdmin.isPending} error={isAdmin.error}>
        {!showDepartmentGroup && !showAppGroup ? (
          <Alert severity="error">Nemáte oprávnění spravovat tuto aplikaci.</Alert>
        ) : (
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={3} alignItems="flex-start">
            {isDesktop ? (
              <Paper
                variant="outlined"
                sx={{ minWidth: 220, flexShrink: 0, position: 'sticky', top: 88, overflow: 'hidden' }}
              >
                <NavList
                  showDepartmentGroup={showDepartmentGroup}
                  showAppGroup={showAppGroup}
                  departmentCode={department?.code}
                  panel={panel}
                  onSelect={setPanel}
                />
              </Paper>
            ) : (
              <Tabs
                variant="scrollable"
                value={panel}
                onChange={(_, value) => setPanel(value)}
                sx={{ borderBottom: 1, borderColor: 'divider', alignSelf: 'stretch' }}
              >
                {allPanels.map((s) => (
                  <Tab key={s.key} value={s.key} icon={s.icon} iconPosition="start" label={s.label} sx={{ minHeight: 48 }} />
                ))}
              </Tabs>
            )}

            <Box sx={{ flexGrow: 1, minWidth: 0, alignSelf: 'stretch', display: 'flex' }}>
              {showDepartmentGroup && department && (
                <>
                  {panel === 'categories' && <CategoriesPanel departmentId={department.id} notify={setSnackbar} />}
                  {panel === 'sections' && <SectionsPanel departmentId={department.id} notify={setSnackbar} />}
                  {panel === 'managers' && <PositionsPanel departmentId={department.id} notify={setSnackbar} />}
                  {panel === 'reservations' && <ReservationsPanel departmentId={department.id} notify={setSnackbar} />}
                  {panel === 'transfer' && <TransferPanel departmentId={department.id} notify={setSnackbar} />}
                  {panel === 'admins' && <DepartmentAdminsPanel departmentId={department.id} notify={setSnackbar} />}
                </>
              )}
              {showAppGroup && panel === 'departments' && <DepartmentsAdminPanel notify={setSnackbar} />}
            </Box>
          </Stack>
        )}
      </QueryStateGate>

      <Snackbar
        open={snackbar !== null}
        autoHideDuration={3500}
        onClose={() => setSnackbar(null)}
        message={snackbar}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
      />
    </>
  );
}
