import { APP_NAME } from '../lib/appInfo';
import { useState, type ReactElement } from 'react';
import ApartmentIcon from '@mui/icons-material/Apartment';
import AssignmentIcon from '@mui/icons-material/Assignment';
import CalendarMonthIcon from '@mui/icons-material/CalendarMonth';
import DarkModeIcon from '@mui/icons-material/DarkMode';
import LightModeIcon from '@mui/icons-material/LightMode';
import LogoutIcon from '@mui/icons-material/Logout';
import MenuIcon from '@mui/icons-material/Menu';
import SettingsIcon from '@mui/icons-material/Settings';
import SupervisedUserCircleIcon from '@mui/icons-material/SupervisedUserCircle';
import {
  AppBar,
  Box,
  Button,
  Chip,
  Divider,
  Drawer,
  IconButton,
  List,
  ListItemButton,
  ListItemIcon,
  ListItemText,
  ListSubheader,
  Menu,
  MenuItem,
  Stack,
  Toolbar,
  Tooltip,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, Outlet, useLocation } from 'react-router';
import { logout, useUser } from '../auth/useUser';
import { assignmentsApi } from '../api/clients/assignments';
import { peopleApi } from '../api/clients/lookups';
import { DeputyDialog } from '../components/DeputyDialog';
import { ErrorBoundary } from '../components/ErrorBoundary';
import { NotificationsMenu } from '../components/NotificationsMenu';
import { useSelectedYear, yearOptions } from '../context/year';
import { useDepartmentContext } from '../context/department';
import { useColorMode } from '../context/colorMode';
import { useIsDepartmentAdmin } from '../hooks/useIsDepartmentAdmin';
import { UserAvatar } from '../components/UserAvatar';
import { useMyPhotoVersion } from '../hooks/useProfilePhoto';
import { navItems } from './navigation';

const railWidth = 72;
const drawerWidth = 260;


export function AppLayout() {
  const { data: user } = useUser();
  const { department, canChange, allDepartments, setDepartment } = useDepartmentContext();
  const { data: isDepartmentAdmin } = useIsDepartmentAdmin();
  const { year, setYear } = useSelectedYear();
  const { mode, toggle: toggleColorMode } = useColorMode();
  const location = useLocation();
  const theme = useTheme();
  const isDesktop = useMediaQuery(theme.breakpoints.up('md'));
  const queryClient = useQueryClient();

  const [mobileOpen, setMobileOpen] = useState(false);
  const [menuOpen, setMenuOpen] = useState(false);
  const [yearMenuAnchor, setYearMenuAnchor] = useState<HTMLElement | null>(null);
  const [departmentMenuAnchor, setDepartmentMenuAnchor] = useState<HTMLElement | null>(null);
  const [deputyOpen, setDeputyOpen] = useState(false);

  
  const showLabels = !isDesktop || menuOpen;

  const pinned = useQuery({
    queryKey: ['assignments', 'pinned'],
    queryFn: assignmentsApi.pinned,
    staleTime: 2 * 60_000,
    enabled: !!user,
  });

  const deputyQuery = useQuery({
    queryKey: ['people', 'deputy', user?.id],
    queryFn: () => peopleApi.getDeputy(user!.id!),
    enabled: !!user?.id,
    staleTime: 5 * 60_000,
  });

  const myPhotoVersion = useMyPhotoVersion();

  const isNonProd = user?.environment && user.environment !== 'Production';

  const statusLabel = user?.isSuperAdmin
    ? 'Administrátor aplikace'
    : isDepartmentAdmin
      ? 'Správce útvaru'
      : 'Uživatel';

  
  const withRailTooltip = (label: string, node: ReactElement) =>
    showLabels ? node : (
      <Tooltip title={label} placement="right">
        {node}
      </Tooltip>
    );

  const drawerContent = (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
      <Toolbar />
      <Divider />
      <Box sx={{ flexGrow: 1, overflowY: 'auto', overflowX: 'hidden' }}>
        <List>
          {navItems
            .filter((item) => !item.visibleFor || (user && item.visibleFor(user)))
            .map((item) =>
              item.href ? (
                <Box key={item.href}>
                  {withRailTooltip(
                    item.label,
                    <ListItemButton
                      component="a"
                      href={item.href}
                      target="_blank"
                      rel="noopener noreferrer"
                      onClick={() => setMobileOpen(false)}
                      sx={{ justifyContent: showLabels ? 'flex-start' : 'center' }}
                    >
                      <ListItemIcon sx={{ minWidth: 0, mr: showLabels ? 2 : 0, justifyContent: 'center' }}>
                        <item.icon />
                      </ListItemIcon>
                      {showLabels && <ListItemText primary={item.label} primaryTypographyProps={{ noWrap: true }} />}
                    </ListItemButton>,
                  )}
                </Box>
              ) : (
                <Box key={item.to}>
                  {withRailTooltip(
                    item.label,
                    <ListItemButton
                      component={Link}
                      to={item.to}
                      selected={location.pathname === item.to}
                      onClick={() => setMobileOpen(false)}
                      sx={{ justifyContent: showLabels ? 'flex-start' : 'center' }}
                    >
                      <ListItemIcon sx={{ minWidth: 0, mr: showLabels ? 2 : 0, justifyContent: 'center' }}>
                        <item.icon color={location.pathname === item.to ? 'primary' : undefined} />
                      </ListItemIcon>
                      {showLabels && <ListItemText primary={item.label} primaryTypographyProps={{ noWrap: true }} />}
                    </ListItemButton>,
                  )}
                </Box>
              ),
            )}
          {isDepartmentAdmin === true && department && (
            <Box>
              {withRailTooltip(
                'Správa',
                <ListItemButton
                  component={Link}
                  to="/admin"
                  selected={location.pathname === '/admin'}
                  onClick={() => setMobileOpen(false)}
                  sx={{ justifyContent: showLabels ? 'flex-start' : 'center' }}
                >
                  <ListItemIcon sx={{ minWidth: 0, mr: showLabels ? 2 : 0, justifyContent: 'center' }}>
                    <SettingsIcon color={location.pathname === '/admin' ? 'primary' : undefined} />
                  </ListItemIcon>
                  {showLabels && <ListItemText primary="Správa" primaryTypographyProps={{ noWrap: true }} />}
                </ListItemButton>,
              )}
            </Box>
          )}
        </List>
        {showLabels && pinned.data && pinned.data.length > 0 && (
          <>
            <Divider />
            <List
              subheader={
                <ListSubheader component="div" sx={{ lineHeight: '32px', pt: 0.5 }}>
                  Připnuté úkoly
                </ListSubheader>
              }
            >
              {pinned.data.map((a) => (
                <ListItemButton
                  key={a.id}
                  component={Link}
                  to={`/assignments/${a.id}`}
                  selected={location.pathname === `/assignments/${a.id}`}
                  onClick={() => setMobileOpen(false)}
                  sx={{ py: 0.5 }}
                >
                  <ListItemIcon sx={{ minWidth: 36 }}>
                    <AssignmentIcon fontSize="small" color="disabled" />
                  </ListItemIcon>
                  <ListItemText
                    primary={a.name}
                    primaryTypographyProps={{ variant: 'body2', noWrap: true }}
                  />
                </ListItemButton>
              ))}
            </List>
          </>
        )}
      </Box>
    </Box>
  );

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh' }}>
      <AppBar position="fixed" sx={{ zIndex: theme.zIndex.drawer + 1 }}>
        <Toolbar>
          {!isDesktop && (
            <IconButton color="inherit" edge="start" onClick={() => setMobileOpen(true)} sx={{ mr: 1 }}>
              <MenuIcon />
            </IconButton>
          )}
          {isDesktop && (
            <Tooltip title={menuOpen ? 'Sbalit nabídku' : 'Rozbalit nabídku'}>
              <IconButton
                color="inherit"
                edge="start"
                onClick={() => setMenuOpen((open) => !open)}
                sx={{ mr: 1 }}
              >
                <MenuIcon />
              </IconButton>
            </Tooltip>
          )}

          <Box
            sx={{
              width: 32,
              height: 32,
              flexShrink: 0,
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              borderRadius: 1.5,
              bgcolor: 'rgba(255,255,255,0.15)',
              color: '#FFFFFF',
            }}
          >
            <AssignmentIcon fontSize="small" />
          </Box>
          <Typography variant="h6" fontWeight={700} noWrap sx={{ ml: 1.5, mr: 1.5 }}>
            {APP_NAME}
          </Typography>

          {isNonProd && (
            <Chip
              label={user.environment}
              size="small"
              color="warning"
              sx={{ fontWeight: 700, fontSize: '0.65rem' }}
            />
          )}

          <Box sx={{ flexGrow: 1 }} />

          {}
          {user?.id && (
            <>
              <Tooltip title="Nastavit zástupce">
                <Button
                  color="inherit"
                  startIcon={<SupervisedUserCircleIcon />}
                  onClick={() => setDeputyOpen(true)}
                  sx={{ mr: 1, textTransform: 'none', minWidth: 0 }}
                  size="small"
                >
                  {deputyQuery.data?.displayName ?? 'Zástupce'}
                </Button>
              </Tooltip>
              <DeputyDialog
                userGuid={user.id}
                open={deputyOpen}
                onClose={() => setDeputyOpen(false)}
              />
            </>
          )}

          {}
          <Tooltip title={mode === 'dark' ? 'Přepnout na světlý režim' : 'Přepnout na tmavý režim'}>
            <IconButton color="inherit" onClick={toggleColorMode} sx={{ mr: 1 }}>
              {mode === 'dark' ? <LightModeIcon /> : <DarkModeIcon />}
            </IconButton>
          </Tooltip>

          {}
          <NotificationsMenu />

          <Divider
            orientation="vertical"
            flexItem
            sx={{ mx: 1, my: 1.5, borderColor: 'rgba(255,255,255,0.3)' }}
          />

          {}
          <Button
            color="inherit"
            startIcon={<CalendarMonthIcon />}
            onClick={(e) => setYearMenuAnchor(e.currentTarget)}
            sx={{ mr: 1 }}
          >
            {year}
          </Button>
          <Menu
            anchorEl={yearMenuAnchor}
            open={yearMenuAnchor !== null}
            onClose={() => setYearMenuAnchor(null)}
          >
            {yearOptions.map((y) => (
              <MenuItem
                key={y}
                selected={y === year}
                onClick={() => {
                  setYear(y);
                  setYearMenuAnchor(null);
                }}
              >
                {y}
              </MenuItem>
            ))}
          </Menu>

          {}
          {department && (
            canChange ? (
              <>
                <Tooltip title="Přepnout útvar">
                  <Button
                    color="inherit"
                    startIcon={<ApartmentIcon />}
                    onClick={(e) => setDepartmentMenuAnchor(e.currentTarget)}
                    sx={{ mr: 1, textTransform: 'none' }}
                  >
                    {department.abbreviation || department.departmentName} {department.code}
                  </Button>
                </Tooltip>
                <Menu
                  anchorEl={departmentMenuAnchor}
                  open={departmentMenuAnchor !== null}
                  onClose={() => setDepartmentMenuAnchor(null)}
                >
                  {allDepartments.map((u) => (
                    <MenuItem
                      key={u.id}
                      selected={u.id === department.id}
                      onClick={() => {
                        setDepartment(u);
                        setDepartmentMenuAnchor(null);
                        
                        queryClient.invalidateQueries({ queryKey: ['assignments'] });
                        queryClient.invalidateQueries({ queryKey: ['departments', 'is-admin'] });
                      }}
                    >
                      {u.code} {u.abbreviation || u.departmentName}
                    </MenuItem>
                  ))}
                </Menu>
              </>
            ) : (
              <Button
                color="inherit"
                startIcon={<ApartmentIcon />}
                disableRipple
                sx={{ mr: 1, textTransform: 'none', cursor: 'default', '&:hover': { backgroundColor: 'transparent' } }}
              >
                {department.abbreviation || department.departmentName} {department.code}
              </Button>
            )
          )}

          <Divider
            orientation="vertical"
            flexItem
            sx={{ mx: 1, my: 1.5, borderColor: 'rgba(255,255,255,0.3)' }}
          />

          {}
          <Stack
            component={Link}
            to="/profile"
            direction="row"
            spacing={1.5}
            alignItems="center"
            sx={{ cursor: 'pointer', textDecoration: 'none', color: 'inherit' }}
          >
            <Stack sx={{ textAlign: 'right', display: { xs: 'none', sm: 'flex' } }}>
              <Typography variant="body2" fontWeight={700} noWrap lineHeight={1.2}>
                {user?.name}
              </Typography>
              <Typography variant="caption" sx={{ opacity: 0.8 }} noWrap lineHeight={1.2}>
                {statusLabel}
              </Typography>
            </Stack>
            <IconButton size="small">
              <UserAvatar guid={user?.id} name={user?.name} version={myPhotoVersion} size={36} />
            </IconButton>
          </Stack>
          <Tooltip title="Odhlásit se">
            <IconButton size="small" onClick={() => logout()} sx={{ color: 'inherit' }}>
              <LogoutIcon />
            </IconButton>
          </Tooltip>
        </Toolbar>
      </AppBar>

      <Box
        component="nav"
        sx={{
          width: { md: menuOpen ? drawerWidth : railWidth },
          flexShrink: 0,
          
          
          
          display: 'flex',
          flexDirection: 'column',
          transition: (t) =>
            t.transitions.create('width', {
              easing: t.transitions.easing.sharp,
              duration: t.transitions.duration.shortest,
            }),
        }}
      >
        <Drawer
          variant={isDesktop ? 'permanent' : 'temporary'}
          open={isDesktop || mobileOpen}
          onClose={() => setMobileOpen(false)}
          ModalProps={{ keepMounted: true }}
          sx={{
            ...(isDesktop && { flexGrow: 1 }),
            '& .MuiDrawer-paper': {
              width: isDesktop ? (menuOpen ? drawerWidth : railWidth) : drawerWidth,
              boxSizing: 'border-box',
              overflowX: 'hidden',
              transition: (t) =>
                t.transitions.create('width', {
                  easing: t.transitions.easing.sharp,
                  duration: t.transitions.duration.shortest,
                }),
              
              
              
              ...(isDesktop && { position: 'relative' }),
            },
          }}
        >
          {drawerContent}
        </Drawer>
      </Box>

      <Box component="main" sx={{ flexGrow: 1, p: 3, minWidth: 0 }}>
        <Toolbar />
        <ErrorBoundary>
          <Outlet />
        </ErrorBoundary>
      </Box>
    </Box>
  );
}
