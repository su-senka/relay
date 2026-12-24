import { useState } from 'react';
import AutorenewIcon from '@mui/icons-material/Autorenew';
import ExpandLessIcon from '@mui/icons-material/ExpandLess';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';
import {
  Avatar,
  Box,
  Button,
  Chip,
  Collapse,
  FormControlLabel,
  Stack,
  Switch,
  Tooltip,
  Typography,
} from '@mui/material';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { changesApi, HISTORY_MAX_TAKE } from '../api/clients/changes';
import type { HistoryEntry, HistoryFieldChange, HistoryItem } from '../api/contracts';
import { EmptyState } from './EmptyState';
import { QueryStateGate } from './QueryStateGate';
import { Surface } from './Surface';
import { UserAvatar } from './UserAvatar';
import { useProfilePhotoVersions } from '../hooks/useProfilePhoto';
import { formatDateTime, formatRelativeTime } from '../lib/format';
import { visuallyHidden } from '../lib/a11y';
import { changedFields, historyFieldText } from '../lib/historyFormat';
import { fallbackHistoryKind, historyKinds } from '../lib/historyLabels';
import { RichHtml } from './RichHtml';

const PAGE_SIZE = 20;





function DescriptionDiff({ field }: { field: HistoryFieldChange }) {
  const [open, setOpen] = useState(false);

  return (
    <Box>
      <Button
        size="small"
        color="inherit"
        onClick={() => setOpen((v) => !v)}
        endIcon={open ? <ExpandLessIcon /> : <ExpandMoreIcon />}
        sx={{ textTransform: 'none', color: 'text.secondary', px: 0.5 }}
      >
        {open ? 'Hide description change' : 'Show description change'}
      </Button>
      <Collapse in={open}>
        <Stack spacing={1} sx={{ mt: 0.5 }}>
          {field.from && (
            <Box sx={{ borderLeft: 3, borderColor: (t) => t.app.data.danger, pl: 1.5 }}>
              <Typography variant="caption" sx={{
                color: 'text.secondary'
              }}>
                Old description
              </Typography>
              <RichHtml html={field.from} gap="0" sx={{ typography: 'body2' }} />
            </Box>
          )}
          {field.to && (
            <Box sx={{ borderLeft: 3, borderColor: 'text.primary', pl: 1.5 }}>
              <Typography variant="caption" sx={{
                color: 'text.secondary'
              }}>
                New description
              </Typography>
              <RichHtml html={field.to} gap="0" sx={{ typography: 'body2' }} />
            </Box>
          )}
        </Stack>
      </Collapse>
    </Box>
  );
}

export function FieldLine({ field, fields }: { field: HistoryFieldChange; fields: HistoryFieldChange[] }) {
  if (field.field === 'Description') return <DescriptionDiff field={field} />;

  const { label, from, to } = historyFieldText(field, fields);

  // Long values (a file name, a sub-task's name) wrap anywhere rather than run out of the card.
  return (
    <Typography variant="body2" component="div" sx={{ display: 'flex', flexWrap: 'wrap', gap: 0.75, alignItems: 'baseline', overflowWrap: 'anywhere', minWidth: 0 }}>
      <Box component="span" sx={{ color: 'text.secondary' }}>
        {label}:
      </Box>
      {from && (
        // A superseded value is a <del> (assistive tech announces it) in secondary ink, not the disabled
        // tone (2.6:1); the strike-through is not the only cue.
        <Box
          component={to ? 'del' : 'span'}
          sx={{ textDecoration: to ? 'line-through' : 'none', color: to ? 'text.secondary' : 'text.primary' }}
        >
          {to && <Box component="span" sx={visuallyHidden}>was: </Box>}
          {from}
        </Box>
      )}
      {from && to && (
        <Box component="span" sx={{ color: 'text.disabled' }} aria-hidden>
          ·
        </Box>
      )}
      {to && <Box component="span">{to}</Box>}
    </Typography>
  );
}

function ItemBlock({ item }: { item: HistoryItem }) {
  const meta = historyKinds[item.kind] ?? fallbackHistoryKind;
  const { Icon } = meta;

  return (
    <Stack direction="row" spacing={1} sx={{
      alignItems: 'flex-start'
    }}>
      <Icon fontSize="small" sx={{ mt: '2px', color: (t) => (meta.tone ? t.app.data[meta.tone] : t.palette.action.active) }} />
      <Box sx={{ minWidth: 0 }}>
        <Typography variant="body2" sx={{
          fontWeight: 500
        }}>
          {meta.label}
          {item.isSystemGenerated && (
            <Chip label="automatic" size="small" variant="outlined" sx={{ ml: 1, height: 18, fontSize: '0.65rem' }} />
          )}
        </Typography>
        <Stack spacing={0.25} sx={{ mt: 0.25 }}>
          {changedFields(item).map((f, i) => (
            <FieldLine key={`${f.field}-${i}`} field={f} fields={item.fields} />
          ))}
        </Stack>
      </Box>
    </Stack>
  );
}



function EntryCard({
  entry,
  isLast,
  actorPhotoVersion,
}: {
  entry: HistoryEntry;
  isLast: boolean;
  actorPhotoVersion?: number;
}) {
  return (
    <Stack direction="row" spacing={1.5}>
      {}
      <Stack
        sx={{
          alignItems: 'center',
          flexShrink: 0
        }}>
        <Tooltip title={entry.actor.displayName}>
          {entry.isSystemGenerated ? (
            <Avatar sx={{ width: 32, height: 32, fontSize: '0.8rem', bgcolor: 'action.disabled' }}>
              <AutorenewIcon fontSize="small" />
            </Avatar>
          ) : (
            <UserAvatar
              guid={entry.actor.guid}
              name={entry.actor.displayName}
              version={actorPhotoVersion}
              size={32}
              sx={{ fontSize: '0.8rem' }}
            />
          )}
        </Tooltip>
        {!isLast && <Box sx={{ width: '2px', flexGrow: 1, bgcolor: 'divider', mt: 0.5 }} />}
      </Stack>

      <Box sx={{ pb: isLast ? 0 : 2.5, minWidth: 0, flexGrow: 1 }}>
        <Stack
          direction="row"
          spacing={1}
          sx={{
            alignItems: 'baseline',
            flexWrap: 'wrap'
          }}>
          <Typography variant="body2" sx={{
            fontWeight: 600
          }}>
            {entry.actor.displayName}
          </Typography>
          <Tooltip title={formatDateTime(entry.occurredAtUtc)}>
            <Typography
              variant="caption"
              sx={{
                color: 'text.secondary',
                cursor: 'default'
              }}>
              {formatRelativeTime(entry.occurredAtUtc)}
            </Typography>
          </Tooltip>
        </Stack>

        {entry.note && (
          <RichHtml
            html={entry.note}
            gap="0"
            sx={{ mt: 0.5, px: 1.5, py: 1, bgcolor: 'action.hover', borderRadius: 1, typography: 'body2' }}
          />
        )}

        <Stack spacing={1} sx={{ mt: 1 }}>
          {entry.items.map((item, i) => (
            <ItemBlock key={i} item={item} />
          ))}
        </Stack>
      </Box>
    </Stack>
  );
}



export function ChangeHistory({ assignmentId }: { assignmentId: number }) {
  const [showSystem, setShowSystem] = useState(false);
  const [take, setTake] = useState(PAGE_SIZE);

  const query = useQuery({
    queryKey: ['changes', assignmentId, take],
    queryFn: () => changesApi.history(assignmentId, { take }),
    staleTime: 30_000,
    placeholderData: keepPreviousData,
  });

  const entries = (query.data?.entries ?? []).filter((e) => showSystem || !e.isSystemGenerated);
  const hiddenCount = (query.data?.entries.length ?? 0) - entries.length;


  const photoVersions = useProfilePhotoVersions(
    entries.filter((e) => !e.isSystemGenerated).map((e) => e.actor.guid),
  );

  return (
    <Surface
      title="History"
      action={
        <FormControlLabel
          control={<Switch size="small" checked={showSystem} onChange={(e) => setShowSystem(e.target.checked)} />}
          labelPlacement="start"
          label={
            <Typography variant="caption" sx={{
              color: 'text.secondary'
            }}>
              System changes{hiddenCount > 0 && !showSystem ? ` (${hiddenCount})` : ''}
            </Typography>
          }
          sx={{ mx: 0 }}
        />
      }
    >
      <QueryStateGate isPending={query.isPending} error={query.error}>
        {!entries.length ? (
          <EmptyState
            compact
            message={
              hiddenCount > 0
                ? 'All loaded changes are system changes. Turn them on with the switch above.'
                : 'There are no recorded changes for this task.'
            }
          />
        ) : (
          <Box>
            {entries.map((entry, i) => (
              <EntryCard
                key={entry.correlationId}
                entry={entry}
                isLast={i === entries.length - 1}
                actorPhotoVersion={photoVersions.data?.[entry.actor.guid]}
              />
            ))}
          </Box>
        )}
        {query.data?.hasMore && take < HISTORY_MAX_TAKE && (
          <Box sx={{ textAlign: 'center', pt: 1 }}>
            <Button
              size="small"
              onClick={() => setTake((t) => Math.min(t + PAGE_SIZE, HISTORY_MAX_TAKE))}
              disabled={query.isFetching}
            >
              Load older changes
            </Button>
          </Box>
        )}
        {query.data?.hasMore && take >= HISTORY_MAX_TAKE && (
          <Typography
            variant="caption"
            sx={{
              color: 'text.secondary',
              display: 'block',
              textAlign: 'center',
              pt: 1
            }}>
            Showing the first {HISTORY_MAX_TAKE} entries; older changes can't be loaded.
          </Typography>
        )}
      </QueryStateGate>
    </Surface>
  );
}
