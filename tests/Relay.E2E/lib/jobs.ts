import { execFileSync } from 'node:child_process';

/** The Aspire SQL Server container; its name carries a generated suffix. */
function sqlContainer(): string {
  const name = execFileSync('docker', ['ps', '--filter', 'name=^sql-', '--format', '{{.Names}}']).toString().trim().split('\n')[0];
  if (!name) throw new Error('No running SQL Server container (sql-*). Is the AppHost running?');
  return name;
}

/** sqlcmd inside the stack's SQL container; returns the bare output lines. */
export function sql(query: string): string[] {
  const out = execFileSync('docker', [
    'exec', sqlContainer(), 'bash', '-c',
    '/opt/mssql-tools18/bin/sqlcmd -C -I -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -d relaydb -h -1 -W -Q "$1"',
    'sqlcmd', `SET NOCOUNT ON; ${query}`,
  ]).toString();
  return out.split('\n').map((l) => l.trim()).filter(Boolean);
}

/**
 * Runs the daily due-date job now. It has no endpoint, and Hangfire recomputes a recurring job's
 * next run from its cron, so enqueue one run of the same invocation directly.
 */
export function runDueDateJobNow(): number {
  const [id] = sql(`
    DECLARE @inv nvarchar(max) = (SELECT Value FROM HangFire.Hash
      WHERE [Key] = 'recurring-job:check-due-assignments' AND Field = 'Job');
    INSERT INTO HangFire.Job (StateName, InvocationData, Arguments, CreatedAt) VALUES ('Enqueued', @inv, '[null]', SYSUTCDATETIME());
    DECLARE @id bigint = SCOPE_IDENTITY();
    INSERT INTO HangFire.State (JobId, Name, Reason, CreatedAt, Data) VALUES (@id, 'Enqueued', 'e2e', SYSUTCDATETIME(), '{"Queue":"default"}');
    UPDATE HangFire.Job SET StateId = SCOPE_IDENTITY() WHERE Id = @id;
    INSERT INTO HangFire.JobQueue (JobId, Queue) VALUES (@id, 'default');
    SELECT @id;`);
  return Number(id);
}

export function jobState(id: number): string {
  return sql(`SELECT StateName FROM HangFire.Job WHERE Id = ${id}`)[0] ?? '';
}
