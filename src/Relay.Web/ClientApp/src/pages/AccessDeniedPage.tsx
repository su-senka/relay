import BlockRoundedIcon from '@mui/icons-material/BlockRounded';
import { Button } from '@mui/material';
import { Link } from 'react-router';
import { Unavailable } from '../components/Unavailable';

/** Where role-guarded routes send people without the role. Not a lock icon: a lock means a locked assignment here. */
export function AccessDeniedPage() {
  return (
    <Unavailable
      icon={BlockRoundedIcon}
      title="You don't have access here"
      message="This page is only for users with the right permission. If you need it, ask your department admin."
      action={
        <Button component={Link} to="/" variant="contained">
          Go to the home page
        </Button>
      }
    />
  );
}
