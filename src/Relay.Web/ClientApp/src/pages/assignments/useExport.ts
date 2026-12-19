import { useMutation } from '@tanstack/react-query';
import { saveBlob } from '../../api/http';
import { useToast } from '../../context/toast';

/** Runs a server export (whatever list it comes from) and saves the file it returns. */
export function useExport() {
  const toast = useToast();
  return useMutation({
    mutationFn: async (download: () => Promise<{ blob: Blob; fileName: string }>) => {
      const { blob, fileName } = await download();
      saveBlob(blob, fileName);
    },
    onError: () => toast.error("Couldn't create the export. Please try again."),
  });
}
