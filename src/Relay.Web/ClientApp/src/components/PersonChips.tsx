import type { ReactNode } from 'react';
import CloseRoundedIcon from '@mui/icons-material/CloseRounded';
import { Box, IconButton, Stack, Typography } from '@mui/material';
import type { PersonRef } from '../api/contracts';
import { useProfilePhotoVersions } from '../hooks/useProfilePhoto';
import { PersonHover } from './PersonHover';
import { UserAvatar } from './UserAvatar';

/**
 * A role and its people: the label above, one person per line (photo, name; contact card on hover). Lines,
 * not chips: names wrap cleanly, and a second person no longer lands under the label column.
 * Editable on the detail page: `action` beside the label (a "+"), `onRemove` an "×" per person.
 */
export function PersonChips({
  label,
  people,
  action,
  onRemove,
}: {
  label: string;
  people: PersonRef[];
  action?: ReactNode;
  onRemove?: (person: PersonRef) => void;
}) {
  const versions = useProfilePhotoVersions(people.map((p) => p.guid));

  return (
    <Box>
      <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1, mb: 0.5 }}>
        <Typography variant="caption" component="div" sx={{
          color: 'text.secondary'
        }}>
          {label}
        </Typography>
        {action}
      </Box>
      {people.length === 0 ? (
        <Typography variant="body2" sx={{
          color: 'text.secondary'
        }}>
          –
        </Typography>
      ) : (
        <Stack spacing={0.75} component="ul" sx={{ listStyle: 'none', m: 0, p: 0 }}>
          {people.map((person) => (
            <Box component="li" key={person.guid} sx={{ display: 'flex', alignItems: 'center', gap: 1, minWidth: 0 }}>
              <UserAvatar guid={person.guid} name={person.displayName} version={versions.data?.[person.guid]} size={24} />
              <Typography variant="body2" sx={{ overflowWrap: 'anywhere', flex: 1, minWidth: 0 }}>
                <PersonHover guid={person.guid} displayName={person.displayName}>
                  {person.displayName}
                </PersonHover>
              </Typography>
              {onRemove && (
                <IconButton
                  size="small"
                  aria-label={`Remove: ${person.displayName} (${label})`}
                  onClick={() => onRemove(person)}
                  sx={{ color: 'text.secondary', my: -0.5 }}
                >
                  <CloseRoundedIcon fontSize="small" />
                </IconButton>
              )}
            </Box>
          ))}
        </Stack>
      )}
    </Box>
  );
}
