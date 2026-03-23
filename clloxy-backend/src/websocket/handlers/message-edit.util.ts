export function canEditMessage(sentAt: Date): boolean {
  const EDIT_WINDOW_MS = 15 * 60 * 1000;
  return Date.now() - sentAt.getTime() <= EDIT_WINDOW_MS;
}
