import { useState, type ReactNode } from 'react';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import { Box, ButtonBase, Stack, Typography } from '@mui/material';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import { teamsApi } from '../../api/clients/teams';
import { Relationship, type AddTeamResponse, type AssignmentDetail, type TeamSummary, type PersonRef } from '../../api/contracts';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { PersonChips } from '../../components/PersonChips';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { useChosenDepartment } from '../../context/department';
import { useToast } from '../../context/toast';
import { plural } from '../../lib/plural';
import { AddButton } from './DetailFacts';
import { inlineErrorMessage, type SaveResult, type useInlineEdit } from './inlineEdit';

type Edit = ReturnType<typeof useInlineEdit>;

/**
 * People, editable in place: "+" beside a role adds someone, "×" removes
 * them with a way back in the toast instead of a question first. Each person holds one role, so a
 * picker leaves out whoever already has one. The one Solver and the Responsible are changed, not added.
 * Coworker and Informed also offer the chosen department's teams (phase 6): a team adds its
 * members as they are now, and the toast names whoever was left out for holding another role.
 */
export function DetailPeople({
  assignment: a,
  responsible,
  editable,
  responsibleEditable,
  edit,
}: {
  assignment: AssignmentDetail;
  /** Top level: the position holder's holder, undefined without a function; below it the Responsible. */
  responsible: PersonRef | null | undefined;
  editable: boolean;
  responsibleEditable: boolean;
  edit: Edit;
}) {
  const toast = useToast();
  const queryClient = useQueryClient();
  const everyone = [...a.solverList, ...a.coworkers, ...a.informed];
  const shout = (r: SaveResult) => {
    if (!r.ok) toast.error(r.message);
    return r.ok;
  };

  // After a Solver change: offer the new Solver as "Responsible" on the direct sub-tasks the old one
  // issued. Only direct children; the server skips those the caller may not change.
  const [offer, setOffer] = useState<{ open: boolean; from: PersonRef; to: PersonRef; count: number; changeable: number } | null>(null);
  const [offerPending, setOfferPending] = useState(false);

  const offerChildren = async (from: PersonRef, to: PersonRef) => {
    try {
      const { count, changeable } = await assignmentsApi.childrenOwnedBy(a.id, from.guid);
      // Nothing to ask about when this caller can change none of them.
      if (count > 0 && changeable > 0) setOffer({ open: true, from, to, count, changeable });
    } catch {
      // The Solver is already changed; the offer is a convenience.
    }
  };

  const setSolver = async (person: PersonRef) => {
    const previous = a.solverList[0] ?? null;
    if (!shout(await edit.call(() => assignmentsApi.setSolver(a.id, person)))) return;
    if (previous && previous.guid !== person.guid) await offerChildren(previous, person);
  };

  const reassign = async () => {
    if (!offer) return;
    setOfferPending(true);
    try {
      const { changed } = await assignmentsApi.reassignChildrenOwner(a.id, offer.from.guid, offer.to.guid);
      toast(`"Responsible" changed on ${changed} ${plural(changed, ['sub-task', 'sub-tasks'])}.`);
      void queryClient.invalidateQueries({ queryKey: ['assignments'] });
    } catch (e) {
      toast.error(inlineErrorMessage(e));
    } finally {
      setOfferPending(false);
      setOffer({ ...offer, open: false });
    }
  };

  const add = async (person: PersonRef, role: Relationship.Coworker | Relationship.Informed) =>
    shout(await edit.call(() => assignmentsApi.addPerson(a.id, person, role)));

  const { data: department } = useChosenDepartment();
  const teams = useQuery({
    queryKey: ['teams', 'department', department?.id],
    queryFn: () => teamsApi.forDepartment(department!.id),
    enabled: editable && department !== undefined,
    staleTime: 60_000,
  });
  const offeredTeams = (teams.data ?? []).filter((g) => g.memberCount > 0);

  const addTeam = async (team: TeamSummary, role: Relationship.Coworker | Relationship.Informed, label: string) => {
    let result: AddTeamResponse | undefined;
    if (!shout(await edit.call(async () => (result = await assignmentsApi.addTeam(a.id, team.id, role)))) || !result) return;
    const n = result.added;
    const added =
      n === 0
        ? `${label}: nobody new from team ${team.name}.`
        : `${label}: ${n} ${plural(n, ['person', 'people'])} added from team ${team.name}.`;
    toast(result.skipped.length > 0 ? `${added} Already in another role: ${result.skipped.join(', ')}.` : added);
  };

  const remove = async (person: PersonRef, role: Relationship, label: string) => {
    if (!shout(await edit.call(() => assignmentsApi.removePerson(a.id, person.guid, role)))) return;
    toast(`Removed: ${person.displayName} (${label}).`, {
      action:
        role === Relationship.Solver
          ? undefined
          : { label: 'Undo', onClick: () => void add(person, role as Relationship.Coworker | Relationship.Informed) },
    });
  };

  /**
   * A person picker in a popover, with the teams under it when `onTeam` is given; a locked task
   * says that the person picked will see it.
   */
  const picker =
    (label: string, onPick: (person: PersonRef) => void, excluded: PersonRef[], onTeam?: (team: TeamSummary) => void) =>
    (close: () => void) => (
      <Stack spacing={1}>
        <SinglePersonPicker
          label={label}
          autoFocus
          value={null}
          excluded={excluded}
          onChange={(person) => {
            if (!person) return;
            close();
            onPick(person);
          }}
        />
        {onTeam && offeredTeams.length > 0 && (
          <Box>
            <Typography
              variant="caption"
              component="h3"
              id={`teams-${label}`}
              sx={{
                color: 'text.secondary',
                display: 'block',
                mt: 0.5,
                mb: 0.25
              }}>
              Or a whole team
            </Typography>
            <Box component="ul" aria-labelledby={`teams-${label}`} sx={{ listStyle: 'none', m: 0, p: 0, mx: -1, maxHeight: '16rem', overflowY: 'auto', overscrollBehavior: 'contain' }}>
              {offeredTeams.map((g) => {
                const members = `${g.memberCount} ${plural(g.memberCount, ['member', 'members'])}`;
                return (
                  <li key={g.id}>
                    <ButtonBase
                      onClick={() => {
                        close();
                        onTeam(g);
                      }}
                      aria-label={`Team ${g.name}, ${members}`}
                      sx={{
                        width: '100%',
                        justifyContent: 'space-between',
                        gap: 1.5,
                        px: 1,
                        py: 0.75,
                        borderRadius: 1.25,
                        textAlign: 'left',
                        '&:hover': { bgcolor: 'action.hover' },
                      }}
                    >
                      <Typography variant="body2" component="span" sx={{ overflowWrap: 'anywhere' }}>
                        {g.name}
                      </Typography>
                      <Typography
                        variant="caption"
                        component="span"
                        sx={{
                          color: 'text.secondary',
                          flexShrink: 0
                        }}>
                        {members}
                      </Typography>
                    </ButtonBase>
                  </li>
                );
              })}
            </Box>
          </Box>
        )}
        {a.isLocked && (
          <Typography variant="caption" sx={{
            color: 'text.secondary'
          }}>
            The task is locked: whoever is listed on it can see it.
          </Typography>
        )}
      </Stack>
    );

  const change = (label: string, content: (close: () => void) => ReactNode) =>
    editable ? (
      <AddButton label={label} icon={<EditOutlinedIcon fontSize="small" />}>
        {content}
      </AddButton>
    ) : undefined;
  const plus = (label: string, content: (close: () => void) => ReactNode) =>
    editable ? <AddButton label={label}>{content}</AddButton> : undefined;

  const isTopLevel = a.parentId === null;

  return (
    <>
      <Stack spacing={2}>
        {responsible !== undefined && (
          <PersonChips
            label="Responsible"
            people={responsible ? [responsible] : []}
            action={
              // Level 1: whoever holds the position holder function, changed under Details.
              !isTopLevel && responsibleEditable
                ? change(
                    'Change responsible',
                    picker(
                      'Responsible',
                      (person) =>
                        void edit
                          .patch(
                            { responsibleGuid: { from: a.owner?.guid ?? null, to: person.guid } },
                            {
                              describe: {
                                label: 'Responsible',
                                mine: person.displayName,
                                theirs: (x) => x.owner?.displayName ?? '–',
                              },
                            },
                          )
                          .then((r) => r && shout(r)),
                      // May also be the Solver, so nobody is left out.
                      [],
                    ),
                  )
                : undefined
            }
          />
        )}
        <PersonChips
          label="Solver"
          people={a.solverList}
          action={change(
            'Change solver',
            picker(
              'Solver',
              (person) => void setSolver(person),
              everyone,
            ),
          )}
          // From before the one-Solver rule: the extra ones can go; the last one is only replaced.
          onRemove={editable && a.solverList.length > 1 ? (p) => void remove(p, Relationship.Solver, 'Solver') : undefined}
        />
        {(editable || a.coworkers.length > 0) && (
          <PersonChips
            label="Coworker"
            people={a.coworkers}
            action={plus(
              'Add coworker',
              picker('Coworker', (p) => void add(p, Relationship.Coworker), everyone, (g) => void addTeam(g, Relationship.Coworker, 'Coworker')),
            )}
            onRemove={editable ? (p) => void remove(p, Relationship.Coworker, 'Coworker') : undefined}
          />
        )}
        {(editable || a.informed.length > 0) && (
          <PersonChips
            label="Informed"
            people={a.informed}
            action={plus(
              'Add informed',
              picker('Informed', (p) => void add(p, Relationship.Informed), everyone, (g) => void addTeam(g, Relationship.Informed, 'Informed')),
            )}
            onRemove={editable ? (p) => void remove(p, Relationship.Informed, 'Informed') : undefined}
          />
        )}
      </Stack>
      {offer && (
        <ConfirmDialog
          open={offer.open}
          title="Change the sub-tasks too?"
          text={
            `${offer.from.displayName} is Responsible on ${offer.count} direct ${plural(offer.count, ['sub-task', 'sub-tasks'])}. ` +
            `Replace with the new solver ${offer.to.displayName}?` +
            (offer.changeable < offer.count ? ` You can't change ${offer.count - offer.changeable} of them.` : '')
          }
          confirmLabel="Replace"
          confirmColor="primary"
          cancelLabel="Keep"
          pending={offerPending}
          onConfirm={() => void reassign()}
          onClose={() => setOffer({ ...offer, open: false })}
        />
      )}
    </>
  );
}
