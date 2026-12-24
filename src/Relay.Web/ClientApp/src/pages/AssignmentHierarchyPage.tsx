import { useState } from 'react';
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded';
import ArrowDownwardRoundedIcon from '@mui/icons-material/ArrowDownwardRounded';
import ArrowUpwardRoundedIcon from '@mui/icons-material/ArrowUpwardRounded';
import ChevronRightRoundedIcon from '@mui/icons-material/ChevronRightRounded';
import FilterListRoundedIcon from '@mui/icons-material/FilterListRounded';
import MoreHorizRoundedIcon from '@mui/icons-material/MoreHorizRounded';
import { Box, Button, Chip, IconButton, Menu, MenuItem, Skeleton, Stack, TextField, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from 'react-router';
import { assignmentsApi } from '../api/clients/assignments';
import type { HierarchyNode } from '../api/contracts';
import { AddLinkDialog, LinkMark } from '../components/AssignmentLinks';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { LongListBox } from '../components/LongListBox';
import { Surface } from '../components/Surface';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { StatusDot } from '../components/StatusDot';
import { deadlineText, markTone } from '../lib/deadline';
import { assignmentStateLabel, formatAssignmentCode, statuses, type StatusKey } from '../lib/format';
import {
  activeFilterCount,
  applyLevelView,
  defaultLevelView,
  levelSortLabels,
  type LevelSortKey,
  type LevelView,
} from '../lib/hierarchyLevel';

/** Indent per level: wide enough to read the nesting, narrow enough for four levels at 375px. */
const INDENT = 20;

/** Root first, the assignment last: walks up through `parentId`. Trees are a few levels deep. */
async function pathTo(id: number): Promise<HierarchyNode[]> {
  const path = [await assignmentsApi.hierarchy(id)];
  while (path[0].parentId !== null) path.unshift(await assignmentsApi.hierarchy(path[0].parentId));
  return path;
}

/**
 * Sort and filter for one opened level: a quiet line with
 * the order always visible, and "Filter" opening State, text and Deadline for this level only.
 */
function LevelControls({
  name,
  view,
  onChange,
  shown,
  total,
  indent,
  panelId,
}: {
  name: string;
  view: LevelView;
  onChange: (view: LevelView) => void;
  shown: number;
  total: number;
  indent: number;
  panelId: string;
}) {
  const [filterOpen, setFilterOpen] = useState(false);
  const active = activeFilterCount(view);
  const set = (patch: Partial<LevelView>) => onChange({ ...view, ...patch });
  const toggleState = (key: StatusKey) =>
    set({ states: view.states.includes(key) ? view.states.filter((s) => s !== key) : [...view.states, key] });

  return (
    <Box role="group" aria-label={`Sort and filter: ${name}`} sx={{ pl: `${indent}px`, pr: 2.5, pt: 0.5, pb: 1 }}>
      <Stack
        direction="row"
        useFlexGap
        sx={{
          alignItems: 'center',
          flexWrap: 'wrap',
          gap: 1
        }}>
        <TextField
          select
          size="small"
          label="Sort by"
          value={view.sort}
          onChange={(e) => set({ sort: e.target.value as LevelSortKey })}
          sx={{ minWidth: '9rem' }}
        >
          {(Object.keys(levelSortLabels) as LevelSortKey[]).map((key) => (
            <MenuItem key={key} value={key}>
              {levelSortLabels[key]}
            </MenuItem>
          ))}
        </TextField>
        <IconButton
          size="small"
          aria-label={view.descending ? 'Descending' : 'Ascending'}
          onClick={() => set({ descending: !view.descending })}
        >
          {view.descending ? <ArrowDownwardRoundedIcon fontSize="small" /> : <ArrowUpwardRoundedIcon fontSize="small" />}
        </IconButton>
        <Button
          size="small"
          color="inherit"
          startIcon={<FilterListRoundedIcon />}
          aria-expanded={filterOpen}
          aria-controls={filterOpen ? panelId : undefined}
          onClick={() => setFilterOpen((v) => !v)}
          sx={{ color: 'text.secondary' }}
        >
          {active > 0 ? `Filter (${active})` : 'Filter'}
        </Button>
        {active > 0 && (
          <Typography
            variant="caption"
            sx={{
              color: 'text.secondary',
              fontVariantNumeric: 'tabular-nums'
            }}>
            {shown} z {total}
          </Typography>
        )}
      </Stack>
      {filterOpen && (
        <Stack id={panelId} spacing={1.5} sx={{ mt: 1.5 }}>
          <Stack
            direction="row"
            useFlexGap
            role="group"
            aria-label="State"
            sx={{
              flexWrap: 'wrap',
              gap: 0.75
            }}>
            {(Object.keys(statuses) as StatusKey[]).map((key) => {
              const on = view.states.includes(key);
              return (
                <Chip
                  key={key}
                  size="small"
                  label={statuses[key].label}
                  variant={on ? 'filled' : 'outlined'}
                  aria-pressed={on}
                  onClick={() => toggleState(key)}
                  icon={<StatusDot tone={statuses[key].tone} />}
                />
              );
            })}
          </Stack>
          <Stack
            direction="row"
            useFlexGap
            sx={{
              flexWrap: 'wrap',
              gap: 1.5,
              alignItems: 'center'
            }}>
            <TextField
              size="small"
              label="Name or number"
              value={view.q}
              onChange={(e) => set({ q: e.target.value })}
              sx={{ minWidth: '12rem' }}
            />
            <TextField
              size="small"
              type="date"
              label="Due from"
              value={view.from ?? ''}
              onChange={(e) => set({ from: e.target.value || null })}
              slotProps={{ inputLabel: { shrink: true } }}
            />
            <TextField
              size="small"
              type="date"
              label="Due to"
              value={view.to ?? ''}
              onChange={(e) => set({ to: e.target.value || null })}
              slotProps={{ inputLabel: { shrink: true } }}
            />
            {active > 0 && (
              <Button size="small" color="inherit" onClick={() => onChange({ ...defaultLevelView, sort: view.sort, descending: view.descending })}>
                Clear filter
              </Button>
            )}
          </Stack>
        </Stack>
      )}
    </Box>
  );
}

function TreeRow({
  node,
  depth,
  currentId,
  openIds,
  outsideFilter = false,
}: {
  node: HierarchyNode;
  depth: number;
  currentId: number;
  /** Open on arrival: the path down to the assignment, and the assignment itself. */
  openIds: Set<number>;
  /** Kept although its level's filter would hide it: the task the page is about lies here. */
  outsideFilter?: boolean;
}) {
  const [open, setOpen] = useState(node.hasChildren && openIds.has(node.id));
  const [view, setView] = useState<LevelView>(defaultLevelView);
  const [menu, setMenu] = useState<{ anchor: HTMLElement | null; position?: { top: number; left: number } } | null>(null);
  const [linking, setLinking] = useState(false);
  const current = node.id === currentId;
  const teamId = `tree-${node.id}`;
  const childIndent = 8 + (depth + 1) * INDENT + 34;

  const children = useQuery({
    queryKey: ['assignments', 'hierarchy-children', node.id],
    queryFn: () => assignmentsApi.hierarchyChildren(node.id),
    enabled: open,
    staleTime: 30_000,
  });

  const deadline = deadlineText(node.dateOfExpectedCompletion, node.state);
  const all = children.data ?? [];
  const rows = applyLevelView(all, view, openIds);

  const meta = [
    outsideFilter && 'outside the filter',
    formatAssignmentCode(node.code),
    deadline.overdue ? 'Overdue' : assignmentStateLabel(node),
    `${node.percentFinished} %`,
    node.solverList.map((s) => s.displayName).join(', '),
  ].filter(Boolean);

  return (
    <Box
      component="li"
      data-scroll-target={openIds.has(node.id) ? 'true' : undefined}
      sx={{ listStyle: 'none' }}
    >
      <Stack
        direction="row"
        spacing={0.5}
        // The node's menu, as a list row's: right-click, or the ⋯ that shows on hover and focus.
        onContextMenu={(e) => {
          e.preventDefault();
          setMenu({ anchor: null, position: { top: e.clientY, left: e.clientX } });
        }}
        sx={{
          alignItems: 'flex-start',
          pl: `${8 + depth * INDENT}px`,
          pr: 2.5,
          py: 1,
          bgcolor: current ? 'action.hover' : undefined,
          '&:hover .node-menu, &:focus-within .node-menu': { opacity: 1 }
        }}>
        {node.hasChildren ? (
          <IconButton
            size="small"
            aria-expanded={open}
            aria-controls={open ? teamId : undefined}
            aria-label={`${open ? 'Collapse' : 'Expand'} ${node.name}`}
            onClick={() => setOpen((v) => !v)}
          >
            <ChevronRightRoundedIcon
              fontSize="small"
              sx={{
                transform: open ? 'rotate(90deg)' : 'none',
                transition: (t) => `transform .2s ${t.app.easing}`,
              }}
            />
          </IconButton>
        ) : (
          <Box sx={{ width: 30, flexShrink: 0 }} />
        )}
        {/* Padding, not margin, on a wrapper: Stack resets its children's margins. */}
        <Box aria-hidden sx={{ pt: '11.5px', pr: 0.75, flexShrink: 0, display: 'flex' }}>
          <StatusDot tone={markTone(node.state, deadline)} />
        </Box>
        <Box sx={{ minWidth: 0, pt: 0.5 }}>
          <Typography
            component={Link}
            to={`/assignments/${node.id}`}
            aria-current={current ? 'page' : undefined}
            variant="body2"
            sx={{
              color: 'text.primary',
              fontWeight: current ? 600 : 500,
              textDecoration: 'none',
              overflowWrap: 'anywhere',
              '&:hover': { textDecoration: 'underline' },
            }}
          >
            {node.name}
          </Typography>
          <Typography
            variant="caption"
            component="div"
            sx={{
              color: 'text.secondary',
              fontVariantNumeric: 'tabular-nums'
            }}>
            {current && 'This task · '}
            {meta.join(' · ')}
          </Typography>
        </Box>
        <Box sx={{ flexGrow: 1 }} />
        <Box sx={{ pt: 0.5, display: 'flex', alignItems: 'center', gap: 0.5, flexShrink: 0 }}>
          <LinkMark count={node.linkCount} />
          <IconButton
            className="node-menu"
            size="small"
            aria-label={`More actions: ${node.name}`}
            aria-haspopup="menu"
            onClick={(e) => setMenu({ anchor: e.currentTarget })}
            sx={{ opacity: 0, transition: (t) => `opacity .16s ${t.app.easing}`, '@media (hover: none)': { opacity: 1 } }}
          >
            <MoreHorizRoundedIcon fontSize="small" />
          </IconButton>
        </Box>
      </Stack>
      <Menu
        open={menu !== null}
        onClose={() => setMenu(null)}
        anchorEl={menu?.anchor}
        anchorReference={menu?.position ? 'anchorPosition' : 'anchorEl'}
        anchorPosition={menu?.position}
        slotProps={{ list: { 'aria-label': `Actions: ${node.name}` } }}
      >
        <MenuItem
          onClick={() => {
            setMenu(null);
            setLinking(true);
          }}
        >
          Add related…
        </MenuItem>
      </Menu>
      <AddLinkDialog assignment={linking ? node : null} onClose={() => setLinking(false)} />

      {open && all.length >= 2 && (
        <LevelControls
          name={node.name}
          view={view}
          onChange={setView}
          shown={rows.length}
          total={all.length}
          indent={childIndent}
          panelId={`level-filter-${node.id}`}
        />
      )}
      {open && (
        <LongListBox count={rows.length} label={`Sub-tasks: ${node.name}`} indent={childIndent}>
          <Box component="ul" id={teamId} aria-label={`Sub-tasks: ${node.name}`} sx={{ m: 0, p: 0 }}>
            {children.isPending ? (
              <Box component="li" sx={{ listStyle: 'none', pl: `${childIndent}px`, py: 1 }}>
                <Skeleton width={220} />
                <Skeleton width={140} height={16} />
              </Box>
            ) : children.error ? (
              <Box component="li" sx={{ listStyle: 'none', pl: `${childIndent}px`, py: 1 }}>
                <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
                  Couldn't load the sub-tasks.
                </Typography>
              </Box>
            ) : rows.length === 0 && all.length > 0 ? (
              <Box component="li" sx={{ listStyle: 'none', pl: `${childIndent}px`, py: 1 }}>
                <Typography
                  variant="body2"
                  component="span"
                  sx={{
                    color: 'text.secondary',
                    mr: 1
                  }}>
                  No sub-task matches the filter.
                </Typography>
                <Button
                  size="small"
                  color="inherit"
                  onClick={() => setView({ ...defaultLevelView, sort: view.sort, descending: view.descending })}
                >
                  Clear filter
                </Button>
              </Box>
            ) : (
              rows.map(({ node: child, outsideFilter: kept }) => (
                <TreeRow
                  key={child.id}
                  node={child}
                  depth={depth + 1}
                  currentId={currentId}
                  openIds={openIds}
                  outsideFilter={kept}
                />
              ))
            )}
          </Box>
        </LongListBox>
      )}
    </Box>
  );
}

/**
 * The whole tree an assignment belongs to, from its top-level assignment down. It opens along the
 * path to the assignment, which is marked, and shows the assignment's own children; every other
 * branch opens on request.
 */
export function AssignmentHierarchyPage() {
  const { id } = useParams();
  const assignmentId = Number(id);
  useDocumentTitle('Task hierarchy');

  const path = useQuery({
    queryKey: ['assignments', 'hierarchy-path', assignmentId],
    queryFn: () => pathTo(assignmentId),
    enabled: Number.isInteger(assignmentId),
    staleTime: 30_000,
  });

  const node = path.data?.at(-1);
  const openIds = new Set(path.data?.map((n) => n.id));

  return (
    <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
      <Box sx={{ mb: 1, ml: -1 }}>
        <Button
          size="small"
          color="inherit"
          startIcon={<ArrowBackRoundedIcon />}
          component={Link}
          to={`/assignments/${assignmentId}`}
          sx={{ color: 'text.secondary', fontVariantNumeric: 'tabular-nums' }}
        >
          {node ? `Task ${formatAssignmentCode(node.code)}` : 'Task'}
        </Button>
      </Box>
      <PageHeader title="Task hierarchy" subtitle={node?.name} />
      <QueryStateGate
        isPending={path.isPending}
        error={path.error}
        fallback={
          <Surface>
            {[0, 1, 2].map((i) => (
              <Box key={i} sx={{ py: 1, pl: `${i * INDENT}px` }}>
                <Skeleton width={260} />
                <Skeleton width={160} height={16} />
              </Box>
            ))}
          </Surface>
        }
      >
        {path.data && (
          <Surface padding={0} sx={{ py: 1 }}>
            <Box component="ul" aria-label="Task hierarchy" sx={{ m: 0, p: 0 }}>
              <TreeRow node={path.data[0]} depth={0} currentId={assignmentId} openIds={openIds} />
            </Box>
          </Surface>
        )}
      </QueryStateGate>
    </Box>
  );
}
