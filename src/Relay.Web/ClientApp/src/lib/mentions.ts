/**
 * The author's toast after a save whose mentions added people as Informed; null when nobody was added.
 */
export function addedInformedMessage(names: readonly string[] | null | undefined): string | null {
  return names && names.length > 0 ? `Added as Informed: ${names.join(', ')}` : null;
}
