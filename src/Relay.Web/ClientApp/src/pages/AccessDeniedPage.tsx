import LockIcon from '@mui/icons-material/Lock';
import { Button, Stack, Typography } from '@mui/material';
import { Link } from 'react-router';
import { PageHeader } from '../components/PageHeader';


export function AccessDeniedPage() {
  return (
    <>
      <PageHeader title="Přístup odepřen" />
      <Stack spacing={2} alignItems="center" sx={{ mt: 6 }}>
        <LockIcon sx={{ fontSize: 72, color: 'text.disabled' }} />
        <Typography variant="h6" color="text.secondary">
          Nemáte oprávnění pro přístup k této stránce.
        </Typography>
        <Button component={Link} to="/" variant="contained">
          Na hlavní stránku
        </Button>
      </Stack>
    </>
  );
}
