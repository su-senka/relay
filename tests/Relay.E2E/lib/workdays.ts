/**
 * Working days as the API's default calendar counts them (Calendar options: Monday to Friday, no holidays, UTC),
 * so a test against the real clock can pick deadlines the reminder job will match. Dates are 'YYYY-MM-DD' strings.
 * Point the stack at another calendar and this has to follow.
 */
const iso = (d: Date) => d.toISOString().slice(0, 10);
const parse = (s: string) => new Date(`${s}T00:00:00Z`);
export const addDays = (s: string, n: number) => iso(new Date(parse(s).getTime() + n * 86_400_000));

export function isWorkingDay(s: string): boolean {
  const weekday = parse(s).getUTCDay();
  return weekday !== 0 && weekday !== 6;
}

export function addWorkingDays(s: string, n: number): string {
  for (let i = 0; i < n; i++) {
    do s = addDays(s, 1);
    while (!isWorkingDay(s));
  }
  return s;
}

/** Today's date in the calendar's time zone, as the job sees it. */
export const calendarToday = () => iso(new Date());

/** Calendar days from a to b. */
export const daysBetween = (a: string, b: string) => Math.round((parse(b).getTime() - parse(a).getTime()) / 86_400_000);
