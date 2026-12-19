import { Button, Stack, Typography } from '@mui/material';
import { Link } from 'react-router';

export function NotFoundPage() {
  return (
    <Stack spacing={2} alignItems="center" sx={{ mt: 8 }}>
      <Typography variant="h3">404</Typography>
      <Typography color="text.secondary">Stránka nebyla nalezena.</Typography>
      <Button component={Link} to="/" variant="outlined">
        Zpět na úvod
      </Button>
    </Stack>
  );
}
