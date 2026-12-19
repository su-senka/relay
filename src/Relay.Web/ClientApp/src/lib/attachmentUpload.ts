import { attachmentsApi } from '../api/clients/attachments';
import { ApiError } from '../api/http';

export const EMPTY_FILE_MESSAGE = 'The file is empty (0\u00a0B) and can\'t be uploaded.';

/** The API's limit (AttachmentUploadOptions); checked here too, so the create form turns a file down before saving. */
export const MAX_ATTACHMENT_BYTES = 50 * 1024 * 1024;
const TOO_LARGE_MESSAGE = 'The attachment is over the 50\u00a0MB limit.';

export function attachmentErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 403) return 'You don\'t have permission to work with this task\'s attachments.';
    if (error.status === 409) return 'An attachment with the same name already exists.';
    if (error.status === 400) return error.message;
  }
  return 'Something went wrong. Please try again.';
}

/** Why the API would refuse the file, known without sending it; null when it may go. */
export function fileProblem(file: File): string | null {
  if (file.size === 0) return EMPTY_FILE_MESSAGE;
  if (file.size > MAX_ATTACHMENT_BYTES) return TOO_LARGE_MESSAGE;
  return null;
}

const sizeFormat = new Intl.NumberFormat('en-GB', { maximumFractionDigits: 1 });

export function formatFileSize(bytes: number): string {
  // A non-breaking space: the number and its department stay on one line.
  if (bytes < 1024) return `${bytes}\u00a0B`;
  if (bytes < 1024 * 1024) return `${sizeFormat.format(bytes / 1024)}\u00a0kB`;
  return `${sizeFormat.format(bytes / 1024 / 1024)}\u00a0MB`;
}

export interface UploadTarget {
  assignmentId: number;
  year: number;
  departmentCode: number;
  authorGuid: string;
}

/**
 * Uploads one file after another and reports progress after each. Resolves with "name (reason)"
 * for every file that did not go up; never rejects.
 */
export async function uploadAttachments(
  files: File[],
  target: UploadTarget,
  onProgress?: (done: number, total: number) => void,
): Promise<string[]> {
  const failures: string[] = [];
  onProgress?.(0, files.length);
  for (let i = 0; i < files.length; i += 1) {
    const problem = fileProblem(files[i]);
    if (problem) {
      failures.push(`${files[i].name} (${problem})`);
    } else {
      try {
        await attachmentsApi.upload(files[i], { ...target, dateInserted: new Date().toISOString(), overwrite: false });
      } catch (error) {
        failures.push(`${files[i].name} (${attachmentErrorMessage(error)})`);
      }
    }
    onProgress?.(i + 1, files.length);
  }
  return failures;
}
