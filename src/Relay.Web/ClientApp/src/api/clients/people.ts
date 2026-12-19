import { http } from '../http';
import type { AssignmentState } from '../contracts';

const base = '/api/v1/people';

export type PersonRole = 'Created' | 'Responsible' | 'Solver' | 'Coworker' | 'Informed';
/** The disjoint states, as everywhere else: Ongoing is Ongoing (before its deadline). */
export type PersonWorkStatus = 'Ongoing' | 'InReview' | 'Overdue' | 'Completed' | 'Canceled' | 'All';

export interface Spread {
  median: number;
  min: number;
  max: number;
}

export interface PersonOverview {
  person: { guid: string; name: string; mail: string; departmentId: number | null; departmentCode: string | null; departmentName: string | null };
  /** 3, 6 or 12; 0 when a calendar year was asked for. */
  months: number;
  stats: {
    ongoing: number;
    overdue: number;
    dueSoon: number;
    inReview: number;
    closed: number;
    onTimeRate: number | null;
    medianDaysToClose: number | null;
    completedPerMonth: { year: number; month: number; count: number }[];
  };
  givenOutOngoing: number;
  /** Null when the department has too few people with data to show a comparison safely. */
  comparison: {
    people: number;
    ongoing: Spread | null;
    overdue: Spread | null;
    onTimeRate: Spread | null;
    medianDaysToClose: Spread | null;
  } | null;
}

export interface PersonAssignmentRow {
  id: number;
  code: string;
  name: string;
  state: AssignmentState;
  dateStarted: string;
  dateOfExpectedCompletion: string;
  dateClosed: string | null;
  percentFinished: number;
  isLocked: boolean;
  roles: PersonRole[];
  canceledByAncestor: boolean;
}

export interface PersonAssignmentPage {
  items: PersonAssignmentRow[];
  totalCount: number;
  roleCounts: Record<PersonRole, number>;
}

/** One day of a person's activity: their saves (each once) and comments. Days with nothing are left out. */
export interface ActivityDay {
  /** yyyy-mm-dd, the server's local day. */
  date: string;
  changes: number;
  comments: number;
}

export interface PersonActivity {
  year: number;
  days: ActivityDay[];
}

export type OverviewPeriod = { months: 3 | 6 | 12 } | { year: number };

/** A person's hover card. */
export interface PersonContact {
  guid: string;
  displayName: string;
  email: string;
}

export const peopleApi = {
  contact: (guid: string) => http.get<PersonContact>(`${base}/${guid}/contact`),

  overview: (guid: string, period: OverviewPeriod) =>
    http.get<PersonOverview>(
      `${base}/${guid}/overview?${'year' in period ? `year=${period.year}` : `months=${period.months}`}`,
    ),

  activity: (guid: string, year: number) => http.get<PersonActivity>(`${base}/${guid}/activity?year=${year}`),

  assignments: (guid: string, params: { role: PersonRole | null; status: PersonWorkStatus; skip: number; take: number }) => {
    const query = new URLSearchParams({ status: params.status, skip: String(params.skip), take: String(params.take) });
    if (params.role) query.set('role', params.role);
    return http.get<PersonAssignmentPage>(`${base}/${guid}/assignments?${query}`);
  },
};
