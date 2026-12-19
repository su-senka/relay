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
  Divider,
  FormControlLabel,
  Paper,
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
import { UserAvatar } from './UserAvatar';
import { useProfilePhotoVersions } from '../hooks/useProfilePhoto';
import { formatDate, formatDateTime, formatRelativeTime } from '../lib/format';
import {
  fallbackHistoryKind,
  historyFieldLabels,
  historyKinds,
  historyStateValueLabels,
} from '../lib/historyLabels';
import { safeHtml } from '../lib/sanitize';

const PAGE_SIZE = 20;


function displayValue(field: string, raw: string | null, label: string | null): string | null {
  if (label) return label;
  if (raw == null || raw === '') return null;
  
  
  if (field.startsWith('Date')) return /^\d{4}-\d{2}-\d{2}/.test(raw) ? formatDate(raw) : raw;
  if (field === 'State') return historyStateValueLabels[raw] ?? raw;
  if (field === 'PercentFinished' && /^\d+$/.test(raw)) return `${raw} %`;
  return raw;
}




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
        {open ? 'Skrýt změnu znění' : 'Zobrazit změnu znění'}
      </Button>
      <Collapse in={open}>
        <Stack spacing={1} sx={{ mt: 0.5 }}>
          {field.from && (
            <Box sx={{ borderLeft: 3, borderColor: 'error.light', pl: 1.5 }}>
              <Typography variant="caption" color="text.secondary">
                Původní znění
              </Typography>
              <Box
                sx={{ '& p': { m: 0 }, typography: 'body2' }}
                dangerouslySetInnerHTML={{ __html: safeHtml(field.from) }}
              />
            </Box>
          )}
          {field.to && (
            <Box sx={{ borderLeft: 3, borderColor: 'success.light', pl: 1.5 }}>
              <Typography variant="caption" color="text.secondary">
                Nové znění
              </Typography>
              <Box
                sx={{ '& p': { m: 0 }, typography: 'body2' }}
                dangerouslySetInnerHTML={{ __html: safeHtml(field.to) }}
              />
            </Box>
          )}
        </Stack>
      </Collapse>
    </Box>
  );
}

function FieldLine({ field }: { field: HistoryFieldChange }) {
  if (field.field === 'Description') return <DescriptionDiff field={field} />;

  const label = historyFieldLabels[field.field] ?? field.field;
  const from = displayValue(field.field, field.from, field.fromLabel);
  const to = displayValue(field.field, field.to, field.toLabel);

  return (
    <Typography variant="body2" component="div" sx={{ display: 'flex', flexWrap: 'wrap', gap: 0.75, alignItems: 'baseline' }}>
      <Box component="span" sx={{ color: 'text.secondary' }}>
        {label}:
      </Box>
      {from && (
        <Box component="span" sx={{ textDecoration: to ? 'line-through' : 'none', color: to ? 'text.disabled' : 'text.primary' }}>
          {from}
        </Box>
      )}
      {from && to && (
        <Box component="span" sx={{ color: 'text.secondary' }}>
          →
        </Box>
      )}
      {to && <Box component="span">{to}</Box>}
    </Typography>
  );
}

function ItemBlock({ item }: { item: HistoryItem }) {
  const meta = historyKinds[item.kind] ?? fallbackHistoryKind;
  const { Icon } = meta;
  
  
  const changedFields = item.fields.filter((f) => f.from !== f.to);

  return (
    <Stack direction="row" spacing={1} alignItems="flex-start">
      <Icon fontSize="small" color={meta.color ?? 'action'} sx={{ mt: '2px' }} />
      <Box sx={{ minWidth: 0 }}>
        <Typography variant="body2" fontWeight={500}>
          {meta.label}
          {item.isSystemGenerated && (
            <Chip label="automaticky" size="small" variant="outlined" sx={{ ml: 1, height: 18, fontSize: '0.65rem' }} />
          )}
        </Typography>
        <Stack spacing={0.25} sx={{ mt: 0.25 }}>
          {changedFields.map((f, i) => (
            <FieldLine key={`${f.field}-${i}`} field={f} />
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
      <Stack alignItems="center" sx={{ flexShrink: 0 }}>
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
        <Stack direction="row" spacing={1} alignItems="baseline" flexWrap="wrap">
          <Typography variant="body2" fontWeight={600}>
            {entry.actor.displayName}
          </Typography>
          <Tooltip title={formatDateTime(entry.occurredAtUtc)}>
            <Typography variant="caption" color="text.secondary" sx={{ cursor: 'default' }}>
              {formatRelativeTime(entry.occurredAtUtc)}
            </Typography>
          </Tooltip>
        </Stack>

        {entry.note && (
          <Box
            sx={{
              mt: 0.5,
              px: 1.5,
              py: 1,
              bgcolor: 'action.hover',
              borderRadius: 1,
              typography: 'body2',
              '& p': { m: 0 },
            }}
            dangerouslySetInnerHTML={{ __html: safeHtml(entry.note) }}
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
    <Paper variant="outlined">
      <Stack direction="row" alignItems="center" justifyContent="space-between" sx={{ px: 2.5, pt: 1.5, pb: 1 }}>
        <Typography variant="subtitle1">Průběh</Typography>
        <FormControlLabel
          control={<Switch size="small" checked={showSystem} onChange={(e) => setShowSystem(e.target.checked)} />}
          label={
            <Typography variant="caption" color="text.secondary">
              Systémové změny{hiddenCount > 0 && !showSystem ? ` (${hiddenCount})` : ''}
            </Typography>
          }
          sx={{ mr: 0 }}
        />
      </Stack>
      <Divider />
      <QueryStateGate isPending={query.isPending} error={query.error}>
        {!entries.length ? (
          <EmptyState
            message={
              hiddenCount > 0
                ? 'Všechny načtené změny jsou systémové — zobrazíte je přepínačem výše.'
                : 'Ke změnám tohoto úkolu není žádný záznam.'
            }
          />
        ) : (
          <Box sx={{ px: 2.5, py: 2 }}>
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
        {}
        {query.data?.hasMore && take < HISTORY_MAX_TAKE && (
          <Box sx={{ textAlign: 'center', pb: 2 }}>
            <Button
              size="small"
              onClick={() => setTake((t) => Math.min(t + PAGE_SIZE, HISTORY_MAX_TAKE))}
              disabled={query.isFetching}
            >
              Načíst starší změny
            </Button>
          </Box>
        )}
        {query.data?.hasMore && take >= HISTORY_MAX_TAKE && (
          <Typography
            variant="caption"
            color="text.secondary"
            sx={{ display: 'block', textAlign: 'center', pb: 2 }}
          >
            Zobrazeno prvních {HISTORY_MAX_TAKE} záznamů; starší změny nelze načíst.
          </Typography>
        )}
      </QueryStateGate>
    </Paper>
  );
}
