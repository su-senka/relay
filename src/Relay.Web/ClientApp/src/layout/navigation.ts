import type { SvgIconComponent } from '@mui/icons-material';
import AssignmentIcon from '@mui/icons-material/Assignment';
import AssignmentIndIcon from '@mui/icons-material/AssignmentInd';
import DashboardIcon from '@mui/icons-material/Dashboard';
import ViewTimelineIcon from '@mui/icons-material/ViewTimeline';
import type { UserInfo } from '../auth/types';

export interface NavItem {
  to: string;
  label: string;
  icon: SvgIconComponent;
  
  href?: string;
  
  visibleFor?: (user: UserInfo) => boolean;
}


export const navItems: NavItem[] = [
  { to: '/', label: 'Dashboard', icon: DashboardIcon },
  { to: '/assignments', label: 'Přehled úkolů', icon: AssignmentIcon },
  { to: '/personal', label: 'Osobní zobrazení', icon: AssignmentIndIcon },
  {
    to: '/late',
    label: 'Úkoly po termínu',
    icon: ViewTimelineIcon,
    visibleFor: (user) => user.isSuperAdmin || user.roles.length > 0,
  },
];
