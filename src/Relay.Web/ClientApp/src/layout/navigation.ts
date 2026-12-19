import type { SvgIconComponent } from '@mui/icons-material';
import ChecklistRoundedIcon from '@mui/icons-material/ChecklistRounded';
import GridViewRoundedIcon from '@mui/icons-material/GridViewRounded';
import HomeRoundedIcon from '@mui/icons-material/HomeRounded';
import PersonRoundedIcon from '@mui/icons-material/PersonRounded';
import ScheduleRoundedIcon from '@mui/icons-material/ScheduleRounded';
import type { UserInfo } from '../auth/types';

export interface NavItem {
  to: string;
  label: string;
  icon: SvgIconComponent;

  href?: string;

  visibleFor?: (user: UserInfo) => boolean;

  /** Hidden from someone in no department: the page is a department's. */
  needsDepartment?: boolean;
}

export const navItems: NavItem[] = [
  { to: '/my-work', label: 'My work', icon: HomeRoundedIcon },
  { to: '/dashboard', label: 'Dashboard', icon: GridViewRoundedIcon, needsDepartment: true },
  { to: '/assignments', label: 'Tasks', icon: ChecklistRoundedIcon, needsDepartment: true },
  { to: '/personal', label: 'Personal view', icon: PersonRoundedIcon },
  {
    to: '/late',
    label: 'Overdue tasks',
    icon: ScheduleRoundedIcon,
    needsDepartment: true,
    visibleFor: (user) => user.isSuperAdmin || user.roles.length > 0,
  },
];
