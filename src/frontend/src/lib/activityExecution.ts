export function isActivityFinished(status: string | null | undefined): boolean {
  return status === 'Completed' || status === 'Cancelled'
}
