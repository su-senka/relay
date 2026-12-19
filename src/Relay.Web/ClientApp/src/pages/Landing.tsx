import { useDepartmentContext } from '../context/department';
import { Navigate } from 'react-router';
import { useUser } from '../auth/useUser';
import { useIsDepartmentAdmin } from '../hooks/useIsDepartmentAdmin';

/**
 * `/`: app admins and admins of the chosen department land on Dashboard, everyone else on My work
 *. Both pages are open to everyone from the menu.
 */
export function Landing() {
  const { data: user } = useUser();
  const { data: isAdmin } = useIsDepartmentAdmin();
  const { noDepartment } = useDepartmentContext();
  if (user?.isSuperAdmin) return <Navigate to="/dashboard" replace />;
  if (noDepartment) return <Navigate to="/my-work" replace />;
  if (isAdmin === undefined) return null;
  return <Navigate to={isAdmin ? '/dashboard' : '/my-work'} replace />;
}
