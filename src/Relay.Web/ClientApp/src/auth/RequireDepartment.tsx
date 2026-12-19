import type { ReactNode } from 'react';
import ApartmentRoundedIcon from '@mui/icons-material/ApartmentRounded';
import { Button } from '@mui/material';
import { Link } from 'react-router';
import { Unavailable } from '../components/Unavailable';
import { useDepartmentContext } from '../context/department';

/** A department's page: someone in no department gets a way to their own work instead. */
export function RequireDepartment({ children }: { children: ReactNode }) {
  const { noDepartment } = useDepartmentContext();
  if (!noDepartment) return <>{children}</>;
  return (
    <Unavailable
      icon={ApartmentRoundedIcon}
      title="Not in a department yet"
      message="This page belongs to a department. Ask an admin to add you to one; until then you see the tasks you're on."
      action={
        <Button component={Link} to="/my-work" variant="contained">
          Go to my work
        </Button>
      }
    />
  );
}
