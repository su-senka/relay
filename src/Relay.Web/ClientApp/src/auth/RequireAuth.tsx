import type { ReactNode } from 'react';
import { CircularProgress, Stack } from '@mui/material';
import { useUser } from './useUser';
import { SignInPage } from '../pages/SignInPage';


export function RequireAuth({ children }: { children: ReactNode }) {
  const { data: user, isLoading } = useUser();

  if (isLoading) {
    return (
      <Stack alignItems="center" justifyContent="center" sx={{ minHeight: '100vh' }}>
        <CircularProgress />
      </Stack>
    );
  }

  if (!user) {
    return <SignInPage />;
  }

  return <>{children}</>;
}
