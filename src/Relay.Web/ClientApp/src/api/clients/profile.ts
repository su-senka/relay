import { http } from '../http';

const base = '/api/v1/profile';

export interface SetProfilePhotoResponse {
  version: number;
}

export const profileApi = {
  
  uploadPhoto: (file: File) => {
    const form = new FormData();
    form.append('file', file);
    return http.putForm<SetProfilePhotoResponse>(`${base}/photo`, form);
  },

  
  deletePhoto: () => http.delete<void>(`${base}/photo`),

  
  photoBlob: (guid: string, version: number) => http.getBlob(`${base}/${guid}/photo?v=${version}`),

  
  photoVersions: (guids: string[]) =>
    http
      .post<{ versions: Record<string, number> }>(`${base}/photo-versions`, { guids })
      .then((r) => r.versions),
};
