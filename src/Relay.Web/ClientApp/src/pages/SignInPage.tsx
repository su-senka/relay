import { Box, Button, Paper, Stack, Typography } from '@mui/material';
import { login } from '../auth/useUser';
import { AppMark } from '../components/AppMark';
import { useDocumentTitle } from '../hooks/useDocumentTitle';

/**
 * The first screen anyone sees, so it is the quietest one: the mark, the name, one sentence and one
 * button, on the page canvas. No colored slab, no icon that means something else (a lock is
 * "locked assignment" in this app).
 */
export function SignInPage() {
  useDocumentTitle('Sign in');

  return (
    <Stack
      component="main"
      sx={{
        alignItems: 'center',
        justifyContent: 'center',
        minHeight: '100vh',
        bgcolor: 'background.default',
        px: 2
      }}>
      <Paper
        sx={{
          width: '100%',
          maxWidth: 400,
          px: { xs: 3, sm: 5 },
          py: 5,
          borderRadius: (t) => `${t.app.radius.card}px`,
          boxShadow: (t) => t.app.elevation.raised,
        }}
      >
        <Stack
          spacing={3}
          sx={{
            alignItems: 'center',
            textAlign: 'center'
          }}>
          <AppMark size={56} />
          <Box>
            <Typography variant="h2" component="h1">
              Relay
            </Typography>
            <Typography
              sx={{
                color: 'text.secondary',
                mt: 1,
                textWrap: 'balance'
              }}>
              Sign in to continue.
            </Typography>
          </Box>
          {/* Back to the page that asked for sign-in (a shared attachment or e-mail link), not to the
              dashboard. The BFF accepts local URLs only. */}
          <Button variant="contained" size="large" fullWidth onClick={() => login()}>
            Sign in
          </Button>
        </Stack>
      </Paper>
    </Stack>
  );
}
