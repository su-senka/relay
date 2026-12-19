import { useState } from 'react';
import ArrowBackIcon from '@mui/icons-material/ArrowBack';
import ChevronRightIcon from '@mui/icons-material/ChevronRight';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';
import {
  Box,
  Button,
  CircularProgress,
  Chip,
  IconButton,
  LinearProgress,
  Paper,
  Stack,
  Tooltip,
  Typography,
} from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router';
import { assignmentsApi } from '../api/clients/assignments';
import type { HierarchyNode } from '../api/contracts';
import { StateChip } from '../components/AssignmentChips';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { formatAssignmentCode } from '../lib/format';

function HierarchyNodeRow({
  node,
  depth,
  highlightId,
}: {
  node: HierarchyNode;
  depth: number;
  highlightId: number;
}) {
  const [expanded, setExpanded] = useState(false);

  const childrenQuery = useQuery({
    queryKey: ['assignments', 'hierarchy-children', node.id],
    queryFn: () => assignmentsApi.hierarchyChildren(node.id),
    enabled: expanded,
    staleTime: 30_000,
  });

  return (
    <Box>
      <Stack
        direction="row"
        alignItems="center"
        spacing={0.5}
        sx={{
          pl: depth * 3 + 0.5,
          py: 0.75,
          borderLeft: highlightId === node.id ? '3px solid' : '3px solid transparent',
          borderColor: 'primary.main',
          bgcolor: highlightId === node.id ? 'action.selected' : undefined,
        }}
      >
        {node.hasChildren ? (
          <IconButton size="small" onClick={() => setExpanded((v) => !v)}>
            {expanded ? <ExpandMoreIcon fontSize="small" /> : <ChevronRightIcon fontSize="small" />}
          </IconButton>
        ) : (
          <Box sx={{ width: 34 }} />
        )}
        <StateChip state={node.state} />
        <Tooltip title={`${node.percentFinished} % splněno`}>
          <Chip
            size="small"
            label={`${node.percentFinished} %`}
            variant="outlined"
            sx={{ minWidth: 56 }}
          />
        </Tooltip>
        <Typography
          component={Link}
          to={`/assignments/${node.id}`}
          variant="body2"
          sx={{ textDecoration: 'none', '&:hover': { textDecoration: 'underline' } }}
        >
          <strong>{formatAssignmentCode(node.code)}</strong> — {node.name}
        </Typography>
        {node.solverList.length > 0 && (
          <Typography variant="caption" color="text.secondary">
            ({node.solverList.map((s) => s.displayName).join(', ')})
          </Typography>
        )}
      </Stack>

      {expanded && (
        <>
          {childrenQuery.isPending && (
            <Box sx={{ pl: (depth + 1) * 3 + 4, py: 0.5 }}>
              <LinearProgress sx={{ maxWidth: 200 }} />
            </Box>
          )}
          {childrenQuery.data?.map((child) => (
            <HierarchyNodeRow
              key={child.id}
              node={child}
              depth={depth + 1}
              highlightId={highlightId}
            />
          ))}
        </>
      )}
    </Box>
  );
}

export function AssignmentHierarchyPage() {
  const { id } = useParams();
  const assignmentId = Number(id);
  const navigate = useNavigate();
  useDocumentTitle('Hierarchie úkolu');

  const nodeQuery = useQuery({
    queryKey: ['assignments', 'hierarchy', assignmentId],
    queryFn: () => assignmentsApi.hierarchy(assignmentId),
    enabled: Number.isInteger(assignmentId),
    staleTime: 30_000,
  });

  const rootId = nodeQuery.data?.rootId;
  const isRoot = rootId === assignmentId;

  const rootQuery = useQuery({
    queryKey: ['assignments', 'hierarchy', rootId],
    queryFn: () => assignmentsApi.hierarchy(rootId!),
    enabled: rootId !== undefined && !isRoot,
    staleTime: 30_000,
  });

  const rootNode: HierarchyNode | undefined = isRoot ? nodeQuery.data : rootQuery.data;

  return (
    <>
      <PageHeader
        title="Hierarchie úkolu"
        subtitle={nodeQuery.data ? `${formatAssignmentCode(nodeQuery.data.code)} — ${nodeQuery.data.name}` : undefined}
      />
      <Stack direction="row" spacing={1} sx={{ mb: 2 }}>
        <Button size="small" startIcon={<ArrowBackIcon />} onClick={() => navigate(-1)}>
          Zpět
        </Button>
        <Button
          size="small"
          component={Link}
          to={`/assignments/${assignmentId}`}
        >
          Detail úkolu
        </Button>
      </Stack>

      <QueryStateGate isPending={nodeQuery.isPending} error={nodeQuery.error}>
        {rootNode ? (
          <Paper variant="outlined" sx={{ overflow: 'hidden' }}>
            <HierarchyNodeRow node={rootNode} depth={0} highlightId={assignmentId} />
          </Paper>
        ) : (
          !rootQuery.isPending && <Box sx={{ display: 'flex', justifyContent: 'center', p: 3 }}>
            <CircularProgress size={24} />
          </Box>
        )}
      </QueryStateGate>
    </>
  );
}
