import type { ReactNode } from 'react';
import { CircularProgress, Stack } from '@mui/material';
import { useUser } from './useUser';
import { AppMark } from '../components/AppMark';
import { SignInPage } from '../pages/SignInPage';

/** The wait for `/bff/user`: the brand mark at once, announced as loading, a small spinner under it. */
function AuthLoading() {
  return (
    <Stack
      role="status"
      aria-label="Loading"
      spacing={2.5}
      sx={{
        alignItems: 'center',
        justifyContent: 'center',
        minHeight: '100vh',
        bgcolor: 'background.default'
      }}>
      <AppMark size={48} />
      <CircularProgress size={20} />
    </Stack>
  );
}

export function RequireAuth({ children }: { children: ReactNode }) {
  const { data: user, isLoading } = useUser();

  if (isLoading) return <AuthLoading />;

  if (!user) {
    return <SignInPage />;
  }

  return <>{children}</>;
}
