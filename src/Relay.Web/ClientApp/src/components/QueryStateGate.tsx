import type { ReactNode } from 'react';
import { Alert, LinearProgress } from '@mui/material';


export function QueryStateGate({
  isPending,
  error,
  children,
}: {
  isPending: boolean;
  error: unknown;
  children: ReactNode;
}) {
  if (isPending) {
    return <LinearProgress />;
  }

  if (error) {
    return <Alert severity="error">Načtení dat se nezdařilo. Zkuste to prosím znovu.</Alert>;
  }

  return <>{children}</>;
}
