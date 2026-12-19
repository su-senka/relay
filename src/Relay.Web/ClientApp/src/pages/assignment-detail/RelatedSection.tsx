import { useState } from 'react';
import AddIcon from '@mui/icons-material/Add';
import { Button } from '@mui/material';
import type { AssignmentDetail, AssignmentLink } from '../../api/contracts';
import { AddLinkDialog, HIDDEN_LINK, LinkList, type LinkSource } from '../../components/AssignmentLinks';
import { EmptyState } from '../../components/EmptyState';
import { QueryStateGate } from '../../components/QueryStateGate';
import { Surface } from '../../components/Surface';
import { useToast } from '../../context/toast';
import { linkErrorMessage, useAssignmentLinks, useLinkMutations } from '../../hooks/useAssignmentLinks';
import { quiet } from './quiet';

/**
 * "Related tasks": what this task is linked with, in any department and
 * year. "×" removes a link with a way back in the toast, as people are removed.
 */
export function RelatedSection({ assignment: a, editable }: { assignment: AssignmentDetail; editable: boolean }) {
  const toast = useToast();
  const links = useAssignmentLinks(a.id);
  const { add, remove } = useLinkMutations(a.id);
  const [adding, setAdding] = useState(false);
  const source: LinkSource = { id: a.id, name: a.name, code: a.code };
  const count = links.data?.length ?? 0;

  const relink = (targetId: number) => add.mutate(targetId, { onError: (e) => toast.error(linkErrorMessage(e)) });

  const onRemove = (link: AssignmentLink) =>
    remove.mutate(link.id, {
      onSuccess: () => {
        const target = link.target;
        toast(`Removed from related: ${target?.name ?? HIDDEN_LINK.toLowerCase()}.`, {
          action: target ? { label: 'Undo', onClick: () => relink(target.id) } : undefined,
        });
      },
      onError: (e) => toast.error(linkErrorMessage(e)),
    });

  return (
    <Surface
      title={`Related tasks${count ? ` (${count})` : ''}`}
      action={
        editable && (
          <Button size="small" startIcon={<AddIcon />} onClick={() => setAdding(true)} sx={quiet}>
            Add
          </Button>
        )
      }
    >
      <QueryStateGate isPending={links.isPending} error={links.error}>
        {count > 0 ? (
          <LinkList links={links.data!} from={source} onRemove={editable ? onRemove : undefined} />
        ) : (
          <EmptyState compact message="The task has no related tasks." />
        )}
      </QueryStateGate>
      <AddLinkDialog assignment={adding ? source : null} onClose={() => setAdding(false)} />
    </Surface>
  );
}
