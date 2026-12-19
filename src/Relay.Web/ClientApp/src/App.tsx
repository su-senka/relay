import { lazy, Suspense, useMemo, type ReactNode } from 'react';
import { CssBaseline, ThemeProvider } from '@mui/material';
import { MotionConfig } from 'motion/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { Navigate, RouterProvider, createBrowserRouter, useParams } from 'react-router';
import { RequireDepartment } from './auth/RequireDepartment';
import { RequireAuth } from './auth/RequireAuth';
import { useUser } from './auth/useUser';
import type { UserInfo } from './auth/types';
import { YearProvider } from './context/YearProvider';
import { DepartmentProvider } from './context/DepartmentProvider';
import { ColorModeProvider } from './context/ColorModeProvider';
import { useColorMode } from './context/colorMode';
import { buildTheme } from './theme';
import { useIsDepartmentAdmin } from './hooks/useIsDepartmentAdmin';
import { usePrinting } from './hooks/usePrinting';
import { AppLayout } from './layout/AppLayout';
import { AccessDeniedPage } from './pages/AccessDeniedPage';
import { AssignmentHierarchyPage } from './pages/AssignmentHierarchyPage';
import { AssignmentsPage } from './pages/AssignmentsPage';
import { DashboardPage } from './pages/DashboardPage';
import { ApiError } from './api/http';
import { RouteFallback } from './components/RouteFallback';
import { ToastProvider } from './components/ToastProvider';
import { TeamPage } from './pages/TeamPage';
import { LatePage } from './pages/LatePage';
import { Landing } from './pages/Landing';
import { MyWorkPage } from './pages/MyWorkPage';
import { NotFoundPage } from './pages/NotFoundPage';
import { PersonPage } from './pages/PersonPage';
import { PersonalPage } from './pages/PersonalPage';
import { ProfilePage } from './pages/ProfilePage';

// Pages that carry the rich-text editor, the attachment editor or the admin tools load on demand, so the
// first screen does not pay for them (PERF-09).
const AdminConsolePage = lazy(() => import('./pages/AdminConsolePage').then((m) => ({ default: m.AdminConsolePage })));
const AssignmentCreatePage = lazy(() => import('./pages/AssignmentCreatePage').then((m) => ({ default: m.AssignmentCreatePage })));
const AssignmentDetailPage = lazy(() => import('./pages/AssignmentDetailPage').then((m) => ({ default: m.AssignmentDetailPage })));
const AttachmentEditorPage = lazy(() => import('./pages/AttachmentEditorPage').then((m) => ({ default: m.AttachmentEditorPage })));
const ReportPage = lazy(() => import('./pages/ReportPage').then((m) => ({ default: m.ReportPage })));
const DepartmentInfoPage = lazy(() => import('./pages/DepartmentInfoPage').then((m) => ({ default: m.DepartmentInfoPage })));
const ManualPage = lazy(() => import('./pages/ManualPage').then((m) => ({ default: m.ManualPage })));

function Lazy({ children }: { children: ReactNode }) {
  return <Suspense fallback={<RouteFallback />}>{children}</Suspense>;
}

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      // One retry for a network or server hiccup; a 4xx answer won't change on a second ask.
      retry: (failures, error) => failures < 1 && !(error instanceof ApiError && error.status < 500),
      refetchOnWindowFocus: false,
    },
  },
});


function RequireRole({ predicate, children }: { predicate: (user: UserInfo) => boolean; children: ReactNode }) {
  const { data: user } = useUser();
  if (!user) return null;
  if (!predicate(user)) return <Navigate to="/access-denied" replace />;
  return <>{children}</>;
}


function RequireDepartmentAdmin({ children }: { children: ReactNode }) {
  const { data: isAdmin } = useIsDepartmentAdmin();
  if (isAdmin === undefined) return null;
  if (!isAdmin) return <Navigate to="/access-denied" replace />;
  return <>{children}</>;
}

/** `/assignments/:id/edit` from before inline editing: the task's detail, where it is edited now. */
function EditRedirect() {
  const { id } = useParams();
  return <Navigate to={`/assignments/${id}`} replace />;
}

const router = createBrowserRouter([
  {
    path: '/assignments/:id/report',
    element: (
      <RequireAuth>
        <Lazy><ReportPage /></Lazy>
      </RequireAuth>
    ),
  },
  {
    path: '/attachments/:id/edit',
    element: (
      <RequireAuth>
        <Lazy><AttachmentEditorPage /></Lazy>
      </RequireAuth>
    ),
  },
  {
    path: '/attachments/:id/view',
    element: (
      <RequireAuth>
        <Lazy><AttachmentEditorPage mode="view" /></Lazy>
      </RequireAuth>
    ),
  },
  {
    element: (
      <RequireAuth>
        <YearProvider>
          <DepartmentProvider>
            <AppLayout />
          </DepartmentProvider>
        </YearProvider>
      </RequireAuth>
    ),
    children: [
      { path: '/', element: <Landing /> },
      { path: '/dashboard', element: <RequireDepartment><DashboardPage /></RequireDepartment> },
      { path: '/my-work', element: <MyWorkPage /> },
      { path: '/assignments', element: <RequireDepartment><AssignmentsPage /></RequireDepartment> },
      { path: '/assignments/new', element: <Lazy><AssignmentCreatePage /></Lazy> },
      { path: '/assignments/:id', element: <Lazy><AssignmentDetailPage /></Lazy> },
      // Editing is on the detail page now; old links and bookmarks land there.
      { path: '/assignments/:id/edit', element: <EditRedirect /> },
      { path: '/assignments/:id/hierarchy', element: <AssignmentHierarchyPage /> },
      { path: '/profile', element: <ProfilePage /> },
      { path: '/profile/department', element: <RequireDepartment><Lazy><DepartmentInfoPage /></Lazy></RequireDepartment> },
      { path: '/personal', element: <PersonalPage /> },
      { path: '/people/:guid', element: <PersonPage /> },
      { path: '/teams/:id', element: <TeamPage /> },
      { path: '/manual', element: <Lazy><ManualPage /></Lazy> },
      {
        path: '/late',
        element: (
          <RequireRole predicate={(u) => u.isSuperAdmin || u.roles.length > 0}>
            <RequireDepartment>
              <LatePage />
            </RequireDepartment>
          </RequireRole>
        ),
      },
      {
        path: '/admin',
        element: (
          <RequireDepartmentAdmin>
            <Lazy><AdminConsolePage /></Lazy>
          </RequireDepartmentAdmin>
        ),
      },
      { path: '/superadmin', element: <Navigate to="/admin" replace /> },
      { path: '/access-denied', element: <AccessDeniedPage /> },
      // The motion playground, in dev only: the import is dropped from a build.
      ...(import.meta.env.DEV
        ? [{ path: '/dev/motion', lazy: async () => ({ Component: (await import('./pages/MotionDemoPage')).MotionDemoPage }) }]
        : []),
      { path: '*', element: <NotFoundPage /> },
    ],
  },
]);


function ThemedApp() {
  const { mode } = useColorMode();
  // Paper is white: a dark screen prints in the light theme, or its light text would vanish.
  const printing = usePrinting();
  const theme = useMemo(() => buildTheme(printing ? 'light' : mode), [mode, printing]);

  return (
    <ThemeProvider theme={theme}>
      {/* Reduce Motion for the motion-library pieces (file rows, drop zone); CSS motion is components.ts. */}
      <MotionConfig reducedMotion="user">
        <CssBaseline />
        <ToastProvider>
          <RouterProvider router={router} />
        </ToastProvider>
      </MotionConfig>
    </ThemeProvider>
  );
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <ColorModeProvider>
        <ThemedApp />
      </ColorModeProvider>
    </QueryClientProvider>
  );
}
