import { useState, type ReactElement, type ReactNode } from 'react';
import ApartmentRoundedIcon from '@mui/icons-material/ApartmentRounded';
import CalendarTodayRoundedIcon from '@mui/icons-material/CalendarTodayRounded';
import CheckRoundedIcon from '@mui/icons-material/CheckRounded';
import DarkModeRoundedIcon from '@mui/icons-material/DarkModeRounded';
import DescriptionRoundedIcon from '@mui/icons-material/DescriptionRounded';
import LightModeRoundedIcon from '@mui/icons-material/LightModeRounded';
import LogoutRoundedIcon from '@mui/icons-material/LogoutRounded';
import MenuBookRoundedIcon from '@mui/icons-material/MenuBookRounded';
import PersonOutlineRoundedIcon from '@mui/icons-material/PersonOutlineRounded';
import SupportAgentRoundedIcon from '@mui/icons-material/SupportAgentRounded';
import SegmentRoundedIcon from '@mui/icons-material/SegmentRounded';
import SupervisorAccountRoundedIcon from '@mui/icons-material/SupervisorAccountRounded';
import TuneRoundedIcon from '@mui/icons-material/TuneRounded';
import {
  AppBar,
  Box,
  Button,
  ButtonBase,
  Chip,
  Divider,
  Drawer,
  IconButton,
  List,
  ListItemButton,
  ListItemIcon,
  ListItemText,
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
import { AppMark } from '../components/AppMark';
import { DeputyDialog } from '../components/DeputyDialog';
import { ErrorBoundary } from '../components/ErrorBoundary';
import { NotificationsMenu } from '../components/NotificationsMenu';
import { useSelectedYear, yearOptions } from '../context/year';
import { useDepartmentContext } from '../context/department';
import { useColorMode } from '../context/colorMode';
import { useIsDepartmentAdmin } from '../hooks/useIsDepartmentAdmin';
import { useManualInfo } from '../hooks/useManualInfo';
import { UserAvatar } from '../components/UserAvatar';
import { useMyPhotoVersion } from '../hooks/useProfilePhoto';
import { PAGE_CONTENT_ATTR } from '../hooks/useViewportFill';
import { departmentOptionLabel } from '../lib/format';
import { navItems } from './navigation';
import { NoDepartmentBanner } from './NoDepartmentBanner';

const railWidth = 76;
const drawerWidth = 248;

/** One rule for the pill's look, so the button and its read-only twin cannot drift apart. */
const pillSx = {
  borderRadius: 999,
  px: 1.5,
  minHeight: 30,
  display: 'inline-flex',
  alignItems: 'center',
  gap: 0.75,
  color: 'text.primary',
  bgcolor: 'action.hover',
} as const;

/**
 * The quiet pill the toolbar's context switchers wear: readable, but never louder than the page.
 * When there is nothing to switch it is plain text in the same shape, not a button that does
 * nothing: a dead control is still announced and still takes focus.
 */
function ChromeButton({
  icon,
  children,
  onClick,
  title,
  expanded,
}: {
  icon: ReactNode;
  children: ReactNode;
  onClick?: (event: React.MouseEvent<HTMLElement>) => void;
  title?: string;
  expanded?: boolean;
}) {
  if (!onClick) {
    return (
      <Box component="span" sx={{ ...pillSx, typography: 'button', '& svg': { color: 'text.secondary' } }}>
        {icon}
        {children}
      </Box>
    );
  }

  const button = (
    <Button
      onClick={onClick}
      startIcon={icon}
      size="small"
      aria-haspopup="menu"
      aria-expanded={expanded}
      sx={{
        ...pillSx,
        '& .MuiButton-startIcon': { mr: 0, ml: 0, color: 'text.secondary' },
        '&:hover': { bgcolor: 'action.selected' },
      }}
    >
      {children}
    </Button>
  );
  return title ? <Tooltip title={title}>{button}</Tooltip> : button;
}

export function AppLayout() {
  const { data: user } = useUser();
  const { department, canChange, allDepartments, setDepartment, noDepartment } = useDepartmentContext();
  const { data: isDepartmentAdmin } = useIsDepartmentAdmin();
  const manual = useManualInfo();
  const { year, setYear } = useSelectedYear();
  const { mode, toggle: toggleColorMode } = useColorMode();
  const location = useLocation();
  const theme = useTheme();
  const isDesktop = useMediaQuery(theme.breakpoints.up('md'));
  const queryClient = useQueryClient();

  const [mobileOpen, setMobileOpen] = useState(false);
  const [menuOpen, setMenuOpen] = useState(true);
  const [yearMenuAnchor, setYearMenuAnchor] = useState<HTMLElement | null>(null);
  const [departmentMenuAnchor, setDepartmentMenuAnchor] = useState<HTMLElement | null>(null);
  const [accountAnchor, setAccountAnchor] = useState<HTMLElement | null>(null);
  const [deputyOpen, setDeputyOpen] = useState(false);

  const showLabels = !isDesktop || menuOpen;
  const menuToggleLabel = !isDesktop ? 'Open menu' : menuOpen ? 'Collapse menu' : 'Expand menu';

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
    ? 'App admin'
    : isDepartmentAdmin
      ? 'Department admin'
      : 'User';

  const onPinned = pinned.data?.some((a) => location.pathname === `/assignments/${a.id}`) ?? false;
  // The current section stays marked on its sub-pages (detail, edit, new); a pinned item that
  // is open takes the mark instead, so two rows never look selected at once.
  const isCurrent = (to: string) =>
    location.pathname === to || (to !== '/' && location.pathname.startsWith(`${to}/`) && !onPinned);

  const withRailTooltip = (label: string, node: ReactElement) =>
    showLabels ? (
      node
    ) : (
      <Tooltip title={label} placement="right">
        {node}
      </Tooltip>
    );

  const navLink = (to: string, label: string, Icon: typeof TuneRoundedIcon, external?: string) => {
    // An external link opens another site, so it is never the current page.
    const selected = !external && isCurrent(to);
    return withRailTooltip(
      label,
      <ListItemButton
        {...(external
          ? { component: 'a' as const, href: external, target: '_blank', rel: 'noopener noreferrer' }
          : { component: Link, to, selected })}
        aria-current={selected ? 'page' : undefined}
        onClick={() => setMobileOpen(false)}
        sx={{
          justifyContent: showLabels ? 'flex-start' : 'center',
          // Ink on a neutral tint: the accent is ink.
          color: 'text.primary',
        }}
      >
        <ListItemIcon
          sx={{
            minWidth: 0,
            mr: showLabels ? 1.75 : 0,
            justifyContent: 'center',
            color: selected ? 'primary.main' : 'text.secondary',
          }}
        >
          <Icon fontSize="small" />
        </ListItemIcon>
        {showLabels && <ListItemText primary={label} slotProps={{ primary: { variant: 'body1', sx: { overflowWrap: 'break-word' } } }} />}
      </ListItemButton>,
    );
  };

  /** Year and department live in the toolbar from `sm` / `md` up; below that they live here. */
  const contextRows = (
    <>
      <List disablePadding sx={{ '& .MuiListItemButton-root': { mb: 0.25 } }}>
        <ListItemButton onClick={(e) => setYearMenuAnchor(e.currentTarget)} aria-haspopup="menu">
          <ListItemIcon sx={{ minWidth: 0, mr: 1.75, color: 'text.secondary' }}>
            <CalendarTodayRoundedIcon fontSize="small" />
          </ListItemIcon>
          <ListItemText primary="Year" slotProps={{ primary: { variant: 'body1' } }} />
          <Typography variant="body2" sx={{
            color: 'text.secondary'
          }}>
            {year}
          </Typography>
        </ListItemButton>
        {department && (
          <ListItemButton
            disabled={!canChange}
            onClick={(e) => setDepartmentMenuAnchor(e.currentTarget)}
            aria-haspopup="menu"
          >
            <ListItemIcon sx={{ minWidth: 0, mr: 1.75, color: 'text.secondary' }}>
              <ApartmentRoundedIcon fontSize="small" />
            </ListItemIcon>
            <ListItemText primary="Department" slotProps={{ primary: { variant: 'body1' } }} />
            <Typography variant="body2" sx={{
              color: 'text.secondary'
            }}>
              {departmentOptionLabel(department)}
            </Typography>
          </ListItemButton>
        )}
      </List>
      <Divider sx={{ my: 1.5, mx: 2.5 }} />
    </>
  );

  const drawerContent = (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
      <Toolbar />
      <Box sx={{ flexGrow: 1, overflowY: 'auto', overflowX: 'hidden', pt: 1.5 }}>
        {!isDesktop && contextRows}
        <List disablePadding sx={{ '& .MuiListItemButton-root': { mb: 0.25 } }}>
          {navItems
            .filter((item) => !(item.needsDepartment && noDepartment))
            .filter((item) => !item.visibleFor || (user && item.visibleFor(user)))
            .map((item) => (
              <Box key={item.href ?? item.to}>{navLink(item.to, item.label, item.icon, item.href)}</Box>
            ))}
          {isDepartmentAdmin === true && department && <Box>{navLink('/admin', 'Admin', TuneRoundedIcon)}</Box>}
          {/* Hidden until Support__Url is set. */}
          {user?.supportUrl && (
            <Box>{navLink('/support', 'Support', SupportAgentRoundedIcon, user.supportUrl)}</Box>
          )}
          {/* The very last item; only while a manual is uploaded (Admin → Manual). */}
          {manual.data?.exists && <Box>{navLink('/manual', 'Manual', MenuBookRoundedIcon)}</Box>}
        </List>

        {showLabels && pinned.data && pinned.data.length > 0 && (
          <>
            <Divider sx={{ my: 2, mx: 2.5 }} />
            <Typography
              variant="overline"
              sx={{
                color: 'text.secondary',
                display: 'block',
                px: 2.5,
                pb: 0.75
              }}>
              Pinned
            </Typography>
            <List disablePadding>
              {pinned.data.map((a) => (
                <Tooltip key={a.id} title={a.name} placement="right">
                  <ListItemButton
                    component={Link}
                    to={`/assignments/${a.id}`}
                    selected={location.pathname === `/assignments/${a.id}`}
                    aria-current={location.pathname === `/assignments/${a.id}` ? 'page' : undefined}
                    onClick={() => setMobileOpen(false)}
                    sx={{ minHeight: 32 }}
                  >
                    <ListItemIcon sx={{ minWidth: 28, color: 'text.disabled' }}>
                      <DescriptionRoundedIcon fontSize="small" />
                    </ListItemIcon>
                    <ListItemText
                      primary={a.name}
                      slotProps={{ primary: { variant: 'body2', sx: { overflowWrap: 'break-word' } } }}
                    />
                  </ListItemButton>
                </Tooltip>
              ))}
            </List>
          </>
        )}
      </Box>
    </Box>
  );

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh', bgcolor: 'background.default', '@media print': { bgcolor: 'transparent' } }}>
      {/* First tab stop: jumps past the toolbar and sidebar for keyboard and screen-reader users. */}
      <Box
        component="a"
        href="#main"
        className="no-print"
        onClick={(e: React.MouseEvent) => {
          e.preventDefault();
          document.getElementById('main')?.focus();
        }}
        sx={{
          position: 'fixed',
          top: 8,
          left: 8,
          zIndex: (t) => t.zIndex.tooltip + 1,
          px: 2,
          py: 1,
          borderRadius: (t) => `${t.app.radius.control}px`,
          bgcolor: 'background.paper',
          color: 'text.primary',
          boxShadow: (t) => t.app.elevation.raised,
          typography: 'body2',
          fontWeight: 600,
          textDecoration: 'none',
          transform: 'translateY(-200%)',
          '&:focus-visible': { transform: 'none', outline: (t) => `2px solid ${t.app.data.focus}` },
        }}
      >
        Skip to content
      </Box>

      <AppBar position="fixed" className="no-print" sx={{ zIndex: theme.zIndex.drawer + 1 }}>
        <Toolbar sx={{ gap: 1, px: { xs: 1.5, md: 2 } }}>
          <Tooltip title={menuToggleLabel}>
            <IconButton
              edge="start"
              size="small"
              aria-label={menuToggleLabel}
              onClick={() => (isDesktop ? setMenuOpen((open) => !open) : setMobileOpen(true))}
              sx={{ color: 'text.secondary' }}
            >
              <SegmentRoundedIcon />
            </IconButton>
          </Tooltip>

          <Stack
            component={Link}
            to="/"
            direction="row"
            spacing={1.25}
            sx={{
              alignItems: 'center',
              textDecoration: 'none',
              color: 'inherit',
              ml: 0.5,
              mr: 1
            }}>
            <AppMark />
            <Typography
              variant="subtitle1"
              noWrap
              sx={{ fontWeight: 650, display: { xs: 'none', sm: 'block' } }}
            >
              Relay
            </Typography>
          </Stack>

          {/* Not a status, so no status hue: each hue means one state everywhere else. */}
          {isNonProd && <Chip label={user.environment} size="small" variant="outlined" />}

          <Box sx={{ flexGrow: 1 }} />

          <Stack
            direction="row"
            spacing={1}
            sx={{
              alignItems: 'center',
              mr: 0.5
            }}>
            <Box sx={{ display: { xs: 'none', sm: 'block' } }}>
              <ChromeButton
                icon={<CalendarTodayRoundedIcon fontSize="small" />}
                onClick={(e) => setYearMenuAnchor(e.currentTarget)}
                expanded={yearMenuAnchor !== null}
                title="Change year"
              >
                {year}
              </ChromeButton>
            </Box>

            {department && (
              <Box sx={{ display: { xs: 'none', md: 'block' } }}>
                <ChromeButton
                  icon={<ApartmentRoundedIcon fontSize="small" />}
                  onClick={canChange ? (e) => setDepartmentMenuAnchor(e.currentTarget) : undefined}
                  expanded={departmentMenuAnchor !== null}
                  title={canChange ? 'Switch department' : undefined}
                >
                  {departmentOptionLabel(department)}
                </ChromeButton>
              </Box>
            )}
          </Stack>

          <Menu
            anchorEl={yearMenuAnchor}
            open={yearMenuAnchor !== null}
            onClose={() => setYearMenuAnchor(null)}
            slotProps={{ list: { 'aria-label': 'Year' } }}
          >
            {yearOptions.map((y) => (
              <MenuItem
                key={y}
                selected={y === year}
                onClick={() => {
                  setYear(y);
                  setYearMenuAnchor(null);
                  setMobileOpen(false);
                }}
              >
                <ListItemIcon sx={{ minWidth: 26 }}>
                  {y === year && <CheckRoundedIcon fontSize="small" color="primary" />}
                </ListItemIcon>
                {y}
              </MenuItem>
            ))}
          </Menu>

          <Menu
            anchorEl={departmentMenuAnchor}
            open={departmentMenuAnchor !== null}
            onClose={() => setDepartmentMenuAnchor(null)}
            // About eight rows, then the list scrolls; the menu opens on the chosen department, so it is in
            // view. A long name ends in "…" and shows whole on hover.
            slotProps={{ paper: { sx: { maxHeight: 8 * 40 + 16, width: 360, maxWidth: 'calc(100vw - 32px)' } }, list: { 'aria-label': 'Department' } }}
          >
            {allDepartments.map((u) => (
              <MenuItem
                key={u.id}
                selected={u.id === department?.id}
                onClick={() => {
                  setDepartment(u);
                  setDepartmentMenuAnchor(null);
                  setMobileOpen(false);
                  queryClient.invalidateQueries({ queryKey: ['assignments'] });
                  queryClient.invalidateQueries({ queryKey: ['departments', 'is-admin'] });
                }}
              >
                <ListItemIcon sx={{ minWidth: 26 }}>
                  {u.id === department?.id && <CheckRoundedIcon fontSize="small" color="primary" />}
                </ListItemIcon>
                <Typography variant="inherit" noWrap title={departmentOptionLabel(u)}>
                  {departmentOptionLabel(u)}
                </Typography>
              </MenuItem>
            ))}
          </Menu>

          <NotificationsMenu />

          <ButtonBase
            onClick={(e) => setAccountAnchor(e.currentTarget)}
            aria-label={user?.name ? `Account: ${user.name}` : 'Account'}
            aria-haspopup="menu"
            aria-expanded={accountAnchor !== null}
            sx={{
              display: 'flex',
              alignItems: 'center',
              gap: 1,
              ml: 0.5,
              pl: 0.5,
              pr: { xs: 0.5, sm: 1 },
              py: 0.5,
              borderRadius: 999,
              // Touch: 44px around the 30px avatar (rule 9).
              '@media (pointer: coarse)': { minWidth: 44, minHeight: 44, justifyContent: 'center' },
              transition: (t) => `background-color .16s ${t.app.easing}`,
              '&:hover': { bgcolor: 'action.hover' },
            }}
          >
            <UserAvatar guid={user?.id} name={user?.name} version={myPhotoVersion} size={30} />
            <Stack sx={{ textAlign: 'left', display: { xs: 'none', lg: 'flex' }, minWidth: 0 }}>
              <Typography variant="subtitle2" noWrap>
                {user?.name}
              </Typography>
              <Typography variant="caption" noWrap sx={{
                color: 'text.secondary'
              }}>
                {statusLabel}
              </Typography>
            </Stack>
          </ButtonBase>

          <Menu
            anchorEl={accountAnchor}
            open={accountAnchor !== null}
            onClose={() => setAccountAnchor(null)}
            slotProps={{ paper: { sx: { minWidth: 232 } }, list: { 'aria-label': 'Account' } }}
          >
            <Box sx={{ px: 2, pt: 0.5, pb: 1.25, maxWidth: 320 }}>
              <Typography variant="subtitle2">{user?.name}</Typography>
              <Typography variant="caption" component="div" sx={{
                color: 'text.secondary'
              }}>
                {statusLabel}
              </Typography>
            </Box>
            <Divider sx={{ mb: 0.75 }} />
            <MenuItem component={Link} to="/profile" onClick={() => setAccountAnchor(null)}>
              <ListItemIcon>
                <PersonOutlineRoundedIcon fontSize="small" />
              </ListItemIcon>
              My profile
            </MenuItem>
            {user?.id && (
              <MenuItem
                onClick={() => {
                  setAccountAnchor(null);
                  setDeputyOpen(true);
                }}
              >
                <ListItemIcon>
                  <SupervisorAccountRoundedIcon fontSize="small" />
                </ListItemIcon>
                <ListItemText
                  primary="Deputy"
                  secondary={deputyQuery.data?.displayName ?? 'Not set'}
                  slotProps={{ secondary: { variant: 'caption' } }}
                />
              </MenuItem>
            )}
            <MenuItem
              onClick={() => {
                toggleColorMode();
                setAccountAnchor(null);
              }}
            >
              <ListItemIcon>
                {mode === 'dark' ? (
                  <LightModeRoundedIcon fontSize="small" />
                ) : (
                  <DarkModeRoundedIcon fontSize="small" />
                )}
              </ListItemIcon>
              {mode === 'dark' ? 'Light theme' : 'Dark theme'}
            </MenuItem>
            <Divider sx={{ my: 0.75 }} />
            <MenuItem
              onClick={() => {
                setAccountAnchor(null);
                logout();
              }}
            >
              <ListItemIcon>
                <LogoutRoundedIcon fontSize="small" />
              </ListItemIcon>
              Sign out
            </MenuItem>
          </Menu>

          {user?.id && (
            <DeputyDialog userGuid={user.id} open={deputyOpen} onClose={() => setDeputyOpen(false)} />
          )}
        </Toolbar>
      </AppBar>

      <Box
        component="nav"
        aria-label="Main navigation"
        className="no-print"
        sx={{
          width: { md: menuOpen ? drawerWidth : railWidth },
          flexShrink: 0,
          display: 'flex',
          flexDirection: 'column',
          // Desktop: the menu stays put while the page scrolls, and scrolls on its own when it is
          // taller than the window. It no longer makes the page taller.
          position: { md: 'sticky' },
          top: { md: 0 },
          height: { md: '100vh' },
          alignSelf: { md: 'flex-start' },
          transition: (t) => `width .32s ${t.app.easing}`,
        }}
      >
        <Drawer
          variant={isDesktop ? 'permanent' : 'temporary'}
          open={isDesktop || mobileOpen}
          onClose={() => setMobileOpen(false)}
          ModalProps={{ keepMounted: true }}
          sx={{
            ...(isDesktop && { flexGrow: 1, minHeight: 0 }),
            '& .MuiDrawer-paper': {
              width: isDesktop ? (menuOpen ? drawerWidth : railWidth) : drawerWidth,
              boxSizing: 'border-box',
              overflowX: 'hidden',
              transition: (t) => `width .32s ${t.app.easing}`,
              ...(isDesktop && { position: 'relative' }),
            },
          }}
        >
          {drawerContent}
        </Drawer>
      </Box>

      <Box
        component="main"
        id="main"
        tabIndex={-1}
        sx={{
          flexGrow: 1,
          minWidth: 0,
          px: { xs: 2, sm: 3, md: 4 },
          pb: 6,
          outline: 'none',
          '@media print': { p: 0 },
        }}
      >
        <Toolbar className="no-print" />
        <Box {...{ [PAGE_CONTENT_ATTR]: 'true' }} sx={{ pt: 3, '@media print': { pt: 0 } }}>
          {noDepartment && <NoDepartmentBanner />}
          <ErrorBoundary>
            <Outlet />
          </ErrorBoundary>
        </Box>
      </Box>
    </Box>
  );
}
