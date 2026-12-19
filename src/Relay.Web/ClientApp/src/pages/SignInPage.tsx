import { Box, Button, Paper, Stack, Typography } from '@mui/material';
import LoginIcon from '@mui/icons-material/Login';
import LockOutlinedIcon from '@mui/icons-material/LockOutlined';
import { login } from '../auth/useUser';
import { APP_NAME } from '../lib/appInfo';
import { green } from '../theme/tokens';

export function SignInPage() {
  return (
    <Stack
      alignItems="center"
      justifyContent="center"
      sx={{ minHeight: '100vh', bgcolor: 'background.default', px: 2 }}
    >
      <Paper elevation={3} sx={{ width: '100%', maxWidth: 420, overflow: 'hidden' }}>
        {}
        <Box
          sx={{
            bgcolor: green[900],
            color: '#FFFFFF',
            py: 4,
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            gap: 1,
          }}
        >
          <LockOutlinedIcon fontSize="large" />
          <Typography variant="h5" fontWeight={600}>
            {APP_NAME}
          </Typography>
        </Box>
        <Stack spacing={3} sx={{ p: 5, textAlign: 'center' }}>
          <Typography color="text.secondary">
            Pro pokračování se přihlaste svým doménovým účtem.
          </Typography>
          <Button variant="contained" size="large" startIcon={<LoginIcon />} onClick={() => login('/')}>
            Přihlásit se
          </Button>
        </Stack>
      </Paper>
    </Stack>
  );
}
