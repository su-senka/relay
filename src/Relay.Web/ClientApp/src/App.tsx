import { useMemo, type ReactNode } from 'react';
import { CssBaseline, ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { Navigate, RouterProvider, createBrowserRouter } from 'react-router';
import { RequireAuth } from './auth/RequireAuth';
import { useUser } from './auth/useUser';
import type { UserInfo } from './auth/types';
import { YearProvider } from './context/YearProvider';
import { DepartmentProvider } from './context/DepartmentProvider';
import { ColorModeProvider } from './context/ColorModeProvider';
import { useColorMode } from './context/colorMode';
import { buildTheme } from './theme';
import { useIsDepartmentAdmin } from './hooks/useIsDepartmentAdmin';
import { AppLayout } from './layout/AppLayout';
import { AccessDeniedPage } from './pages/AccessDeniedPage';
import { AdminConsolePage } from './pages/AdminConsolePage';
import { AssignmentCreatePage } from './pages/AssignmentCreatePage';
import { AttachmentEditorPage } from './pages/AttachmentEditorPage';
import { AssignmentDetailPage } from './pages/AssignmentDetailPage';
import { AssignmentEditPage } from './pages/AssignmentEditPage';
import { AssignmentHierarchyPage } from './pages/AssignmentHierarchyPage';
import { ReportPage } from './pages/ReportPage';
import { AssignmentsPage } from './pages/AssignmentsPage';
import { DashboardPage } from './pages/DashboardPage';
import { LatePage } from './pages/LatePage';
import { NotFoundPage } from './pages/NotFoundPage';
import { PersonalPage } from './pages/PersonalPage';
import { ProfilePage } from './pages/ProfilePage';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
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

const router = createBrowserRouter([
  {
    path: '/assignments/:id/report',
    element: (
      <RequireAuth>
        <ReportPage />
      </RequireAuth>
    ),
  },
  {
    path: '/attachments/:id/edit',
    element: (
      <RequireAuth>
        <AttachmentEditorPage />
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
      { path: '/', element: <DashboardPage /> },
      { path: '/assignments', element: <AssignmentsPage /> },
      { path: '/assignments/new', element: <AssignmentCreatePage /> },
      { path: '/assignments/:id', element: <AssignmentDetailPage /> },
      { path: '/assignments/:id/edit', element: <AssignmentEditPage /> },
      { path: '/assignments/:id/hierarchy', element: <AssignmentHierarchyPage /> },
      { path: '/profile', element: <ProfilePage /> },
      { path: '/personal', element: <PersonalPage /> },
      {
        path: '/late',
        element: (
          <RequireRole predicate={(u) => u.isSuperAdmin || u.roles.length > 0}>
            <LatePage />
          </RequireRole>
        ),
      },
      {
        path: '/admin',
        element: (
          <RequireDepartmentAdmin>
            <AdminConsolePage />
          </RequireDepartmentAdmin>
        ),
      },
      { path: '/superadmin', element: <Navigate to="/admin" replace /> },
      { path: '/access-denied', element: <AccessDeniedPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
]);


function ThemedApp() {
  const { mode } = useColorMode();
  const theme = useMemo(() => buildTheme(mode), [mode]);

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <RouterProvider router={router} />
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
