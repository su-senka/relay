import LinkOffRoundedIcon from '@mui/icons-material/LinkOffRounded';
import { Button } from '@mui/material';
import { Link } from 'react-router';
import { Unavailable } from '../components/Unavailable';

export function NotFoundPage() {
  return (
    <Unavailable
      icon={LinkOffRoundedIcon}
      title="Page not found"
      message="The link may be incomplete, or the page has moved."
      action={
        <Button component={Link} to="/" variant="contained">
          Go to the home page
        </Button>
      }
    />
  );
}
