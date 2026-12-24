import { useState } from 'react';
import { Link } from 'react-router';
import CloseRoundedIcon from '@mui/icons-material/CloseRounded';
import LinkRoundedIcon from '@mui/icons-material/LinkRounded';
import { Autocomplete, Box, IconButton, Stack, TextField, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { assignmentsApi } from '../api/clients/assignments';
import type { AssignmentLink, LinkedAssignment } from '../api/contracts';
import { useToast } from '../context/toast';
import { useDebouncedValue } from '../hooks/useDebouncedValue';
import { linkErrorMessage, useLinkMutations } from '../hooks/useAssignmentLinks';
import { deadlineText, markTone } from '../lib/deadline';
import { assignmentStateLabel, formatAssignmentCode } from '../lib/format';
import { plural } from '../lib/plural';
import { FormDialog } from './FormDialog';
import { StatusDot } from './StatusDot';

// "Related to": the picker, the list on the detail page and in the
// inspector, and the mark on list rows and hierarchy nodes.

export const HIDDEN_LINK = 'Related task you don\'t have access to';

/** The department and the year of a number: "1000" and "26" of "1000 26 001". */
const departmentOf = (code: string) => code.trim().split(/\s+/)[0];
const yearOf = (code: string) => code.trim().split(/\s+/)[1];

/**
 * Number, then the department and the year only where they differ from the task it is linked from (the
 * number holds both, but nobody reads "1000 25 004" as "another department, last year"), then the state.
 */
function linkedCaption(t: LinkedAssignment, from?: { code: string }): string {
  const deadline = deadlineText(t.dateOfExpectedCompletion, t.state);
  return [
    formatAssignmentCode(t.code),
    (!from || departmentOf(from.code) !== departmentOf(t.code)) && t.departmentAbbreviation,
    from && yearOf(from.code) !== yearOf(t.code) && `rok ${t.year}`,
    deadline.overdue ? 'Overdue' : assignmentStateLabel(t),
  ]
    .filter(Boolean)
    .join(' · ');
}

/** A linked task as one row: its state dot, name and caption. A picker option has no link: it is chosen, not followed. */
function LinkedTitle({ target, from, asLink = true }: { target: LinkedAssignment; from?: { code: string }; asLink?: boolean }) {
  const deadline = deadlineText(target.dateOfExpectedCompletion, target.state);
  return (
    <Stack direction="row" spacing={1} sx={{ minWidth: 0 }}>
      <Box aria-hidden sx={{ pt: '0.4rem', display: 'flex', flexShrink: 0 }}>
        <StatusDot tone={markTone(target.state, deadline)} />
      </Box>
      <Box sx={{ minWidth: 0 }}>
        {asLink ? (
          <Typography
            component={Link}
            to={`/assignments/${target.id}`}
            variant="body2"
            sx={{ color: 'text.primary', fontWeight: 500, textDecoration: 'none', overflowWrap: 'anywhere', '&:hover': { textDecoration: 'underline' } }}
          >
            {target.name}
          </Typography>
        ) : (
          <Typography variant="body2" sx={{ overflowWrap: 'anywhere' }}>
            {target.name}
          </Typography>
        )}
        <Typography
          variant="caption"
          component="div"
          sx={{
            color: 'text.secondary',
            fontVariantNumeric: 'tabular-nums'
          }}>
          {linkedCaption(target, from)}
        </Typography>
      </Box>
    </Stack>
  );
}

/**
 * A task's links, one per row. With `onRemove` each gets an "×"; a task the reader may not open
 * is named only as "Related task you don't have access to".
 */
export function LinkList({
  links,
  from,
  onRemove,
}: {
  links: AssignmentLink[];
  /** The task they are linked from: its department and year are not repeated. */
  from?: { code: string };
  onRemove?: (link: AssignmentLink) => void;
}) {
  return (
    <Stack component="ul" spacing={1.5} sx={{ m: 0, p: 0, listStyle: 'none' }}>
      {links.map((link) => (
        <Stack
          key={link.id}
          component="li"
          direction="row"
          spacing={1}
          sx={{
            alignItems: 'flex-start',
            justifyContent: 'space-between'
          }}>
          {link.target ? (
            <LinkedTitle target={link.target} from={from} />
          ) : (
            <Typography variant="body2" sx={{
              color: 'text.secondary'
            }}>
              {HIDDEN_LINK}
            </Typography>
          )}
          {onRemove && (
            <IconButton
              size="small"
              aria-label={`Remove link: ${link.target?.name ?? HIDDEN_LINK}`}
              onClick={() => onRemove(link)}
              sx={{ color: 'text.secondary', mt: -0.5, flexShrink: 0 }}
            >
              <CloseRoundedIcon fontSize="small" />
            </IconButton>
          )}
        </Stack>
      ))}
    </Stack>
  );
}

/** The link mark on a row: a chain and the count, named for screen readers. */
export function LinkMark({ count }: { count: number | undefined }) {
  if (!count) return null;
  const label = `${count} ${plural(count, ['related task', 'related tasks'])}`;
  return (
    <Box
      component="span"
      role="img"
      aria-label={label}
      title={label}
      sx={{ display: 'inline-flex', alignItems: 'center', gap: 0.25, color: 'text.secondary', typography: 'caption', fontVariantNumeric: 'tabular-nums', flexShrink: 0 }}
    >
      <LinkRoundedIcon aria-hidden sx={{ fontSize: '1rem' }} />
      {count}
    </Box>
  );
}

/**
 * "Add related task": search by name or number across levels, departments and years; tasks
 * already linked, and the task itself, are not offered.
 */
export function AddLinkDialog({
  assignment,
  onClose,
}: {
  /** The task to link from; null keeps the dialog closed. */
  assignment: LinkSource | null;
  onClose: () => void;
}) {
  return assignment ? <AddLinkForm key={assignment.id} assignment={assignment} onClose={onClose} /> : null;
}

/** The task a link is added from: its department and year are not repeated in the options. */
export interface LinkSource {
  id: number;
  name: string;
  code: string;
}

function AddLinkForm({ assignment, onClose }: { assignment: LinkSource; onClose: () => void }) {
  const toast = useToast();
  const { add } = useLinkMutations(assignment.id);
  const [input, setInput] = useState('');
  const [picked, setPicked] = useState<LinkedAssignment | null>(null);
  const [error, setError] = useState<string | null>(null);
  const term = useDebouncedValue(input.trim(), 300);

  const candidates = useQuery({
    queryKey: ['assignments', 'link-candidates', assignment.id, term],
    queryFn: () => assignmentsApi.linkCandidates(assignment.id, term),
    enabled: term.length >= 2,
    staleTime: 30_000,
  });

  const submit = () => {
    if (!picked) {
      setError('Pick a task.');
      return;
    }
    add.mutate(picked.id, {
      onSuccess: () => {
        toast('Link added.');
        onClose();
      },
      onError: (e) => setError(linkErrorMessage(e)),
    });
  };

  return (
    <FormDialog
      open
      title="Add related task"
      submitLabel="Add"
      pending={add.isPending}
      onSubmit={submit}
      onClose={onClose}
    >
      <Typography variant="body2" sx={{
        color: 'text.secondary'
      }}>
        To "{assignment.name}". Both tasks will show the link.
      </Typography>
      <Autocomplete
        value={picked}
        onChange={(_, value) => {
          setPicked(value);
          setError(null);
        }}
        inputValue={input}
        onInputChange={(_, value) => setInput(value)}
        options={candidates.data ?? []}
        filterOptions={(x) => x}
        getOptionLabel={(o) => `${formatAssignmentCode(o.code)} ${o.name}`}
        isOptionEqualToValue={(a, b) => a.id === b.id}
        loading={candidates.isFetching}
        noOptionsText={
          term.length < 2
            ? 'Type at least 2 characters of a name or number.'
            : candidates.isError
              ? 'The search failed.'
              : 'No task matches.'
        }
        renderOption={({ key, ...props }, o) => (
          <Box component="li" key={key} {...props}>
            <LinkedTitle target={o} from={assignment} asLink={false} />
          </Box>
        )}
        renderInput={(params) => (
          <TextField
            {...params}
            autoFocus
            label="Task"
            placeholder="Name or number"
            error={!!error}
            helperText={error ?? 'From any department and year, sub-tasks too.'}
          />
        )}
      />
    </FormDialog>
  );
}
