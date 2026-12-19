import { forwardRef, useEffect, useState } from 'react';
import { Avatar } from '@mui/material';
import type { AvatarProps } from '@mui/material';
import { useProfilePhotoBlob } from '../hooks/useProfilePhoto';
import { initials } from '../lib/format';

interface UserAvatarProps extends Omit<AvatarProps, 'src' | 'children'> {

  guid?: string | null;

  name?: string | null;

  version?: number;

  size?: number;
}


export const UserAvatar = forwardRef<HTMLDivElement, UserAvatarProps>(function UserAvatar(
  { guid, name, version, size = 40, sx, ...rest },
  ref,
) {
  const { data: blob } = useProfilePhotoBlob(guid, version);
  const [url, setUrl] = useState<string>();

  useEffect(() => {
    if (!blob) {
      setUrl(undefined);
      return;
    }
    const objectUrl = URL.createObjectURL(blob);
    setUrl(objectUrl);
    return () => URL.revokeObjectURL(objectUrl);
  }, [blob]);

  return (
    <Avatar
      ref={ref}
      src={url}

      // Initials scale with the circle (at the default font size they spilled out of a 24px avatar),
      // never under 12px, the smallest text the app uses.
      sx={[{ width: size, height: size, fontSize: Math.max(12, Math.round(size * 0.42)) }, ...(Array.isArray(sx) ? sx : [sx])]}
      {...rest}
    >
      {!url && initials(name ?? '?')}
    </Avatar>
  );
});
