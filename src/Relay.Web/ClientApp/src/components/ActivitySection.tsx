import { Skeleton } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { peopleApi } from '../api/clients/people';
import { ActivityCalendar } from './ActivityCalendar';
import { QueryStateGate } from './QueryStateGate';
import { Surface } from './Surface';

/**
 * A person's year of activity as a card: My work (one's own) and the person page. The year is
 * the app bar's. Another year keeps the old squares up while it loads, so the card doesn't blink.
 */
export function ActivitySection({ guid, year, title }: { guid: string; year: number; title: string }) {
  const activity = useQuery({
    queryKey: ['people', guid, 'activity', year],
    queryFn: () => peopleApi.activity(guid, year),
    placeholderData: (previous, previousQuery) => (previousQuery?.queryKey[1] === guid ? previous : undefined),
  });

  return (
    <Surface title={title} subtitle={`Task changes and comments day by day, ${year}`}>
      <QueryStateGate isPending={activity.isPending} error={activity.error} fallback={<Skeleton variant="rounded" height={150} />}>
        {activity.data && <ActivityCalendar year={activity.data.year} days={activity.data.days} label={`${title}, rok ${activity.data.year}`} />}
      </QueryStateGate>
    </Surface>
  );
}
