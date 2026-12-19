import { useState } from 'react';
import { Box } from '@mui/material';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useNavigate, useSearchParams } from 'react-router';
import { assignmentsApi } from '../api/clients/assignments';
import { ApiError } from '../api/http';
import { useUser } from '../auth/useUser';
import { EmptyState } from '../components/EmptyState';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { useToast } from '../context/toast';
import { useChosenDepartment } from '../context/department';
import { useSelectedYear } from '../context/year';
import { useCanCreateTopLevel } from '../hooks/useCanCreateTopLevel';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { uploadAttachments } from '../lib/attachmentUpload';
import { currentYear, formatAssignmentCode } from '../lib/format';
import { addedInformedMessage } from '../lib/mentions';
import { AssignmentForm, PAGE_WIDTH } from './assignment-form/AssignmentForm';
import { newValues, ownDepartmentFirst, type FormValues } from './assignment-form/formModel';

function parsePositiveInt(raw: string | null): number | null {
  if (raw === null) return null;
  const value = Number(raw);
  return Number.isInteger(value) && value > 0 ? value : null;
}

/** What the detail page gets after a create whose attachments did not all go up. */
export interface CreatedState {
  failedUploads: string[];
}

/**
 * New task, or a new sub-assignment with `?parentId=` (inherits the parent's year and sections).
 * Attachments picked in the form upload after the task is saved; one that fails does not undo
 * the task: the detail opens and names the files to add again.
 */
export function AssignmentCreatePage() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const parentId = parsePositiveInt(searchParams.get('parentId'));
  const { data: department, isPending: departmentPending } = useChosenDepartment();
  const { data: user } = useUser();
  const toast = useToast();
  const { year: globalYear } = useSelectedYear();
  useDocumentTitle(parentId !== null ? 'Create sub-task' : 'New task');
  const [uploading, setUploading] = useState<{ done: number; total: number } | null>(null);

  const parent = useQuery({
    queryKey: ['assignments', 'detail', parentId],
    queryFn: () => assignmentsApi.detail(parentId!),
    enabled: parentId !== null,
  });

  const create = useMutation({
    mutationFn: (v: FormValues) =>
      assignmentsApi.create({
        percentFinished: 0,
        dateStarted: v.dateStarted,
        parentId,
        year: parent.data ? parent.data.year : v.year,
        level: parent.data ? parent.data.level + 1 : 1,
        name: v.name.trim(),
        dateOfExpectedCompletion: v.dateDue,
        categoryId: v.categoryId === '' ? null : v.categoryId,
        description: v.description,
        sectionIds: v.sections.map((c) => c.id),
        positionId: parentId === null ? (v.position?.id ?? null) : null,
        responsibleGuid: parentId !== null ? (v.responsible?.guid ?? null) : null,
        solverGuids: v.solvers.map((p) => p.guid),
        coworkersGuids: v.coworkers.map((p) => p.guid),
        informedGuids: v.informed.map((p) => p.guid),
        departmentIds: parentId === null && v.share ? [department!.id, ...v.extraDepartments.map((u) => u.id)] : [department!.id],
        reservedNumberGuid: parentId === null && !v.autoNumber && v.reservation ? v.reservation.guid : undefined,
        tags: v.tags.map((tag) => (typeof tag === 'string' ? { id: 0, name: tag } : { id: tag.id, name: tag.name })),
      }),
  });

  const submitError = create.error
    ? create.error instanceof ApiError
      ? create.error.message
      : "Couldn't create the task. Please try again."
    : null;

  // A top-level task only by an app admin or an admin or position holder of the
  // caller's department; a sub-task only by someone on the parent or an admin or position holder of its department. The
  // buttons are hidden for everyone else; this covers a typed or old link. The server refuses it too.
  const canCreateTopLevel = useCanCreateTopLevel();
  const allowed = parentId === null ? canCreateTopLevel : parent.data?.canCreateSubAssignment;
  const ready = department !== undefined && (parentId === null || parent.data !== undefined) && allowed === true;
  const me = user?.id ? { guid: user.id, displayName: user.name ?? '', username: '', email: '' } : null;

  return (
    <>
      <Box sx={{ maxWidth: PAGE_WIDTH, mx: 'auto' }}>
        <PageHeader
          title={parentId !== null ? 'Create sub-task' : 'New task'}
          subtitle={parent.data ? `v ${formatAssignmentCode(parent.data.code)} - ${parent.data.name}` : undefined}
        />
      </Box>
      <QueryStateGate
        isPending={departmentPending || (parentId !== null ? parent.isPending : canCreateTopLevel === undefined)}
        error={parent.error}
      >
        {allowed === false && (
          <EmptyState
            message={
              parentId === null
                ? "You can't create a top-level task. Department admins and position holders create those."
                : "You can't create a sub-task of this task. The people on it, department admins and position holders create those."
            }
          />
        )}
        {ready && (
          <AssignmentForm
            departmentId={department.id}
            currentDepartment={department}
            sectionDepartments={parent.data ? ownDepartmentFirst(parent.data) : [department]}
            initial={newValues(globalYear, parent.data ?? null, me)}
            parent={parent.data ?? null}
            topLevel={parentId === null}
            depth={parentId === null ? 1 : (parent.data?.depth ?? 0) + 1}
            years={[globalYear, currentYear, currentYear + 1]}
            canShare={user?.isSuperAdmin ?? false}
            submitLabel="Create task"
            pendingLabel={uploading ? `Uploading ${uploading.done}/${uploading.total}…` : 'Creating…'}
            cancelTo={parentId !== null ? `/assignments/${parentId}` : '/assignments'}
            submitError={submitError}
            onSubmit={async (v, { files }) => {
              const created = await create.mutateAsync(v);
              const failedUploads =
                files.length === 0
                  ? []
                  : await uploadAttachments(
                      files,
                      // As the detail page's AttachmentsSection sends them.
                      { assignmentId: created.id, authorGuid: user?.id ?? '', year: new Date(v.dateStarted).getFullYear(), departmentCode: department!.code },
                      (done, total) => setUploading({ done, total }),
                    );
              setUploading(null);
              const added = addedInformedMessage(created.addedInformed);
              if (added) toast(added);
              navigate(`/assignments/${created.id}`, {
                state: failedUploads.length > 0 ? ({ failedUploads } satisfies CreatedState) : undefined,
              });
            }}
          />
        )}
      </QueryStateGate>
    </>
  );
}
