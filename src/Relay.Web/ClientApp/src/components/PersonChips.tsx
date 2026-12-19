import { Chip, Stack, Tooltip, Typography } from '@mui/material';
import type { PersonRef } from '../api/contracts';
import { useProfilePhotoVersions } from '../hooks/useProfilePhoto';
import { UserAvatar } from './UserAvatar';


export function PersonChips({ label, people }: { label: string; people: PersonRef[] }) {
  const versions = useProfilePhotoVersions(people.map((p) => p.guid));

  return (
    <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
      <Typography variant="body2" color="text.secondary" sx={{ minWidth: 110 }}>
        {label}
      </Typography>
      {people.length === 0 ? (
        <Typography variant="body2">–</Typography>
      ) : (
        people.map((person) => (
          <Tooltip key={person.guid} title={person.email || person.username}>
            <Chip
              size="small"
              variant="outlined"
              avatar={
                <UserAvatar
                  guid={person.guid}
                  name={person.displayName}
                  version={versions.data?.[person.guid]}
                  size={24}
                />
              }
              label={person.displayName}
            />
          </Tooltip>
        ))
      )}
    </Stack>
  );
}
