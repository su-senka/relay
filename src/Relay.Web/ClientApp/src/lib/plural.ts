/** English plural: 1 → one, everything else (0, 2+) → other. */
export function plural(count: number, forms: readonly [one: string, other: string]): string {
  return Math.abs(count) === 1 ? forms[0] : forms[1];
}

/** "3 selected tasks", for the delete confirmations. */
export function selectedAssignments(count: number): string {
  return `${count} ${plural(count, ['selected task', 'selected tasks'])}`;
}

/**
 * The text of the delete confirmation: what is selected, the sub-tasks that go with it (delete takes the whole
 * subtree), and that it cannot be undone.
 */
export function deleteConfirmText(selected: number, subTaskCount: number): string {
  const withSubTasks = subTaskCount > 0 ? ` Their sub-tasks (${subTaskCount}) are deleted too.` : '';
  return `Delete ${selectedAssignments(selected)}?${withSubTasks} This can't be undone.`;
}

/** "5 days overdue". */
export function daysOverdue(days: number): string {
  return `${days} ${plural(days, ['day', 'days'])} overdue`;
}
