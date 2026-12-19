import { useState } from 'react';
import SupervisedUserCircleIcon from '@mui/icons-material/SupervisedUserCircle';
import {
  Alert,
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Stack,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { peopleApi } from '../api/clients/lookups';
import type { PersonRef } from '../api/contracts';
import { SinglePersonPicker } from './SinglePersonPicker';

interface DeputyDialogProps {
  userGuid: string;
  open: boolean;
  onClose: () => void;
}

export function DeputyDialog({ userGuid, open, onClose }: DeputyDialogProps) {
  const queryClient = useQueryClient();
  const [selected, setSelected] = useState<PersonRef | null>(null);
  const [initialized, setInitialized] = useState(false);

  const deputyQuery = useQuery({
    queryKey: ['people', 'deputy', userGuid],
    queryFn: () => peopleApi.getDeputy(userGuid),
    enabled: open,
  });

  
  if (deputyQuery.isSuccess && !initialized) {
    setSelected(deputyQuery.data);
    setInitialized(true);
  }

  const saveMutation = useMutation({
    mutationFn: (deputy: PersonRef | null) =>
      peopleApi.setDeputy({ delegatorGuid: userGuid, newDeputy: deputy }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['people', 'deputy', userGuid] });
      onClose();
    },
  });

  const handleClose = () => {
    setInitialized(false);
    setSelected(null);
    onClose();
  };

  return (
    <Dialog open={open} onClose={handleClose} fullWidth maxWidth="xs">
      <DialogTitle>
        <Stack direction="row" spacing={1} alignItems="center">
          <SupervisedUserCircleIcon />
          <span>Zástupce</span>
        </Stack>
      </DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          <Typography variant="body2" color="text.secondary">
            Zástupce může jednat vaším jménem po dobu vaší nepřítomnosti.
          </Typography>
          <SinglePersonPicker label="Zástupce" value={selected} onChange={setSelected} />
          {saveMutation.isError && (
            <Alert severity="error">Uložení se nezdařilo. Zkuste to prosím znovu.</Alert>
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        {selected !== null && (
          <Button
            onClick={() => saveMutation.mutate(null)}
            disabled={saveMutation.isPending}
            color="error"
          >
            Odebrat zástupce
          </Button>
        )}
        <Button onClick={handleClose}>Zrušit</Button>
        <Button
          variant="contained"
          onClick={() => saveMutation.mutate(selected)}
          disabled={saveMutation.isPending}
        >
          Uložit
        </Button>
      </DialogActions>
    </Dialog>
  );
}
