import { Component, type ReactNode } from 'react';
import ErrorOutlineRoundedIcon from '@mui/icons-material/ErrorOutlineRounded';
import { Button } from '@mui/material';
import { Unavailable } from './Unavailable';

interface Props {
  children: ReactNode;
}

interface State {
  error: Error | null;
}

/** A render crash inside the shell: the shell stays, the page says so and offers a reload. */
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
      <Unavailable
        icon={ErrorOutlineRoundedIcon}
        title="Couldn't show this page"
        message="Something unexpected went wrong. Reload the page; if it happens again, report it with the text below."
        action={
          <Button variant="contained" onClick={() => window.location.reload()}>
            Reload
          </Button>
        }
        detail={this.state.error.message}
      />
    );
  }
}
