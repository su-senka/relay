import { Alert } from '@mui/material';

/**
 * Someone who signed in but is in no department yet. They see the assignments they are on and can
 * work on those; department pages and new top-level assignments wait until an admin adds them.
 */
export function NoDepartmentBanner() {
  return (
    <Alert severity="info" className="no-print" sx={{ mb: 3 }}>
      You're not in a department yet, so you only see the tasks you're on. Ask an admin to add you to one.
    </Alert>
  );
}
