import { useState } from 'react';
import { Alert, Button, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { peopleApi } from '../api/clients/lookups';
import type { PersonRef } from '../api/contracts';
import { useToast } from '../context/toast';
import { FormDialog } from './FormDialog';
import { SinglePersonPicker } from './SinglePersonPicker';

interface DeputyDialogProps {
  userGuid: string;
  open: boolean;
  onClose: () => void;
}

export function DeputyDialog({ userGuid, open, onClose }: DeputyDialogProps) {
  const queryClient = useQueryClient();
  const toast = useToast();
  const [selected, setSelected] = useState<PersonRef | null>(null);
  const [initialized, setInitialized] = useState(false);

  const deputyQuery = useQuery({
    queryKey: ['people', 'deputy', userGuid],
    queryFn: () => peopleApi.getDeputy(userGuid),
    enabled: open,
  });

  // Seed the picker from the saved deputy once per opening.
  if (deputyQuery.isSuccess && !initialized) {
    setSelected(deputyQuery.data);
    setInitialized(true);
  }

  // Every way out resets the draft, so the next opening starts from what is saved, not from
  // whatever was last picked or removed.
  const handleClose = () => {
    setInitialized(false);
    setSelected(null);
    onClose();
  };

  const saveMutation = useMutation({
    mutationFn: (deputy: PersonRef | null) =>
      peopleApi.setDeputy({ delegatorGuid: userGuid, newDeputy: deputy }),
    onSuccess: (_result, deputy) => {
      queryClient.invalidateQueries({ queryKey: ['people', 'deputy', userGuid] });
      toast(deputy ? 'Deputy saved.' : 'Deputy removed.');
      handleClose();
    },
  });

  return (
    <FormDialog
      open={open}
      title="Deputy"
      maxWidth="xs"
      pending={saveMutation.isPending}
      onSubmit={() => saveMutation.mutate(selected)}
      onClose={handleClose}
      secondaryAction={
        deputyQuery.data ? (
          <Button color="error" onClick={() => saveMutation.mutate(null)} disabled={saveMutation.isPending}>
            Remove deputy
          </Button>
        ) : undefined
      }
    >
      <Typography variant="body2" sx={{
        color: 'text.secondary'
      }}>
        Your deputy can act for you while you are away.
      </Typography>
      <SinglePersonPicker label="Deputy" value={selected} onChange={setSelected} />
      {saveMutation.isError && <Alert severity="error">Couldn't save. Please try again.</Alert>}
    </FormDialog>
  );
}
