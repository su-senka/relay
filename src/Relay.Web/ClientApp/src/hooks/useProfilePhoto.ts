import { useQuery } from '@tanstack/react-query';
import { profileApi } from '../api/clients/profile';
import { useUser } from '../auth/useUser';


export function useProfilePhotoVersions(guids: (string | null | undefined)[]) {
  const key = [...new Set(guids.filter((g): g is string => !!g))].sort();
  return useQuery({
    queryKey: ['profile', 'photo-versions', key],
    queryFn: () => profileApi.photoVersions(key),
    enabled: key.length > 0,
    staleTime: 60_000,
  });
}


export function useMyPhotoVersion(): number | undefined {
  const { data: user } = useUser();
  const versions = useProfilePhotoVersions([user?.id]);
  return user?.id ? versions.data?.[user.id] : undefined;
}


export function useProfilePhotoBlob(guid: string | null | undefined, version: number | undefined) {
  return useQuery({
    queryKey: ['profile', 'photo', guid, version],
    queryFn: () => profileApi.photoBlob(guid!, version!),
    enabled: !!guid && !!version,
    staleTime: Infinity,
  });
}
