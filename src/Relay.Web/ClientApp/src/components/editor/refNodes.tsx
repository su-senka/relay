import { Box, Stack, Typography } from '@mui/material';
import Mention from '@tiptap/extension-mention';
import { PluginKey } from '@tiptap/pm/state';
import { ReactNodeViewRenderer } from '@tiptap/react';
import { assignmentsApi } from '../../api/clients/assignments';
import { peopleApi } from '../../api/clients/lookups';
import type { LinkedAssignment, MentionCandidate } from '../../api/contracts';
import { deadlineText, markTone } from '../../lib/deadline';
import { shortAssignmentCode } from '../../lib/format';
import type { RefKind } from '../../lib/richText';
import { RefNodeView } from '../refs/RefNodeView';
import { StatusDot } from '../StatusDot';
import { createSuggestionRender, type SuggestionSource } from './suggestionMenu';

// References in the editor. Stored as
// <span data-ref="assignment|person" data-id="…">fallback text</span>, the contract the server checks.

function refNode<T>(name: string, kind: RefKind, char: '#' | '@', source: SuggestionSource<T>) {
  return Mention.extend({
    name,
    addAttributes: () => ({
      id: { default: null, parseHTML: (el: HTMLElement) => el.getAttribute('data-id'), renderHTML: () => ({}) },
      label: { default: null, parseHTML: (el: HTMLElement) => el.textContent, renderHTML: () => ({}) },
      kind: { default: kind, parseHTML: () => kind, renderHTML: () => ({}) },
      mentionSuggestionChar: { default: char, parseHTML: () => char, renderHTML: () => ({}) },
    }),
    parseHTML: () => [{ tag: `span[data-ref="${kind}"][data-id]`, priority: 60 }],
    renderHTML: ({ node }) => ['span', { 'data-ref': kind, 'data-id': String(node.attrs.id) }, String(node.attrs.label ?? char)],
    renderText: ({ node }) => String(node.attrs.label ?? char),
    addNodeView: () => ReactNodeViewRenderer(RefNodeView, { as: 'span' }),
  }).configure({
    // Backspace after a chip removes it whole, not back into its trigger text.
    deleteTriggerWithBackspace: true,
    suggestion: {
      char,
      pluginKey: new PluginKey(name),
      // Only at the start of a line or after a space: URLs, "a#b" and e-mail addresses don't trigger it.
      allowedPrefixes: [' '],
      startOfLine: false,
      allowSpaces: true,
      items: () => [],
      render: createSuggestionRender(source),
    },
  });
}

export interface RefOptions {
  /** The task the text belongs to; none on "New task". Read when the menu searches, so it may change. */
  assignmentId: () => number | undefined;
  /** The department chosen in the sidebar: `#` offers only its tasks. */
  departmentId: () => number | undefined;
  /** The signed-in user's department code: their people come first in the directory. */
  departmentCode: () => number | undefined;
  /** The signed-in user: never offered by `@`. */
  userId: () => string | undefined;
}

type PersonItem = Pick<MentionCandidate, 'guid' | 'displayName' | 'email'> & Partial<Pick<MentionCandidate, 'isParticipant'>>;

/** `#` and `@` for one editor. */
export function createRefExtensions(options: RefOptions) {
  const assignmentRef = refNode<LinkedAssignment>('assignmentRef', 'assignment', '#', {
    label: 'Tasks',
    // Only the chosen department's tasks, never the task being written in.
    search: async (q) => {
      const departmentId = options.departmentId();
      return departmentId === undefined ? [] : assignmentsApi.lookup(q, departmentId, options.assignmentId());
    },
    emptyQuery: () => ({ hint: 'Type a task number or name' }),
    keyOf: (a) => String(a.id),
    attrsOf: (a) => ({ id: a.id, label: `#${shortAssignmentCode(a.code)}` }),
    renderItem: (a) => (
      <Stack
        direction="row"
        spacing={1}
        sx={{
          alignItems: 'center',
          minWidth: 0
        }}>
        <StatusDot tone={markTone(a.state, deadlineText(a.dateOfExpectedCompletion, a.state))} />
        <Typography variant="body2" sx={{ fontVariantNumeric: 'tabular-nums', flexShrink: 0 }}>
          {shortAssignmentCode(a.code)}
        </Typography>
        <Typography variant="body2" sx={{ minWidth: 0, flex: 1, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
          {a.name}
        </Typography>
        <Typography
          variant="caption"
          sx={{
            color: 'text.secondary',
            flexShrink: 0
          }}>
          {a.year}
        </Typography>
      </Stack>
    ),
  });

  const personRef = refNode<PersonItem>('personRef', 'person', '@', {
    label: 'People',
    search: async (q) => {
      const id = options.assignmentId();
      if (id !== undefined) return assignmentsApi.mentionCandidates(id, q);
      // "New task": the directory, without yourself.
      const me = options.userId()?.toLowerCase();
      return (await peopleApi.search(q, 8, options.departmentCode() ?? 0)).filter((p) => p.guid.toLowerCase() !== me);
    },
    // With a task: its people at once. On "New task" there is nobody to offer before a name.
    emptyQuery: () => (options.assignmentId() !== undefined ? true : { hint: 'Type a name' }),
    keyOf: (p) => p.guid,
    attrsOf: (p) => ({ id: p.guid.toLowerCase(), label: `@${p.displayName}` }),
    renderItem: (p) => (
      <Box sx={{ minWidth: 0 }}>
        <Stack direction="row" spacing={1} sx={{
          alignItems: 'baseline'
        }}>
          <Typography variant="body2" sx={{ overflowWrap: 'anywhere' }}>
            {p.displayName}
          </Typography>
          {p.isParticipant && (
            <Typography variant="caption" sx={{
              color: 'text.secondary'
            }}>
              on the task
            </Typography>
          )}
        </Stack>
        {/* On a task, anyone not on it joins Informed when the text is saved. */}
        <Typography
          variant="caption"
          component="div"
          sx={{
            color: 'text.secondary',
            overflowWrap: 'anywhere'
          }}>
          {p.isParticipant === false ? 'Will be added as Informed' : p.email}
        </Typography>
      </Box>
    ),
  });

  return [assignmentRef, personRef];
}
