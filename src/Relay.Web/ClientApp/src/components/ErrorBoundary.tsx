import { Component, type ReactNode } from 'react';
import { Alert, AlertTitle, Button, Container } from '@mui/material';

interface Props {
  children: ReactNode;
}

interface State {
  error: Error | null;
}


export class ErrorBoundary extends Component<Props, State> {
  state: State = { error: null };

  static getDerivedStateFromError(error: Error): State {
    return { error };
  }

  render() {
    if (this.state.error === null) {
      return this.props.children;
    }

    return (
      <Container maxWidth="sm" sx={{ mt: 8 }}>
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => window.location.assign('/')}>
              Znovu načíst
            </Button>
          }
        >
          <AlertTitle>Došlo k neočekávané chybě</AlertTitle>
          {this.state.error.message}
        </Alert>
      </Container>
    );
  }
}
