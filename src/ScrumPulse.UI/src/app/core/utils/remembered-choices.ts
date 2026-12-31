import { RoleType } from '../models/scrum.models';
import { choiceStorage } from './choice-storage';

// Storage can be blocked, so all of this is optional.

const ROLE = 'scrumpulse_current_role';
const SQUAD = 'scrumpulse.selection.navbar.squad';
const MAP_STYLE = 'scrumpulse.overview.map';
const REPORT_SAVED = 'scrumpulse.developer-report.saved';
const IMPORTED_PEOPLE = 'scrumpulse.import.people';
const SQUAD_OF_EARLIER_RELEASES = 'scrumpulse_current_team_id';

/** Empty when "All squads" was chosen. */
export function readSquadId(): string | null {
  return attempt('read the last squad', () => choiceStorage().getItem(SQUAD) ?? choiceStorage().getItem(SQUAD_OF_EARLIER_RELEASES)) ?? null;
}

export function rememberSquadId(id: string | null): void {
  attempt('remember the squad', () => {
    choiceStorage().setItem(SQUAD, id ?? '');
    if (id) choiceStorage().setItem(SQUAD_OF_EARLIER_RELEASES, id);
    else choiceStorage().removeItem(SQUAD_OF_EARLIER_RELEASES);
  });
}

export function readRole(): RoleType | null {
  return (attempt('read the last role', () => choiceStorage().getItem(ROLE)) ?? null) as RoleType | null;
}

export function rememberRole(role: RoleType): void {
  attempt('remember the role', () => choiceStorage().setItem(ROLE, role));
}

/** When a developer report was last saved on this computer. */
export function readReportSaved(): string | null {
  return attempt('read when the last report was saved', () => choiceStorage().getItem(REPORT_SAVED)) ?? null;
}

export function rememberReportSaved(date: string): void {
  attempt('remember when the report was saved', () => choiceStorage().setItem(REPORT_SAVED, date));
}

/** Roster member by the name in an imported file. Kept here because the name must not reach the server. */
export function readImportedPeople(): Record<string, string> {
  return attempt('read who is who in imported files', () => JSON.parse(choiceStorage().getItem(IMPORTED_PEOPLE) ?? '{}')) ?? {};
}

export function rememberImportedPeople(memberByName: Record<string, string>): void {
  attempt('remember who is who in imported files', () => choiceStorage().setItem(IMPORTED_PEOPLE, JSON.stringify(memberByName)));
}

export type MapStyle = 'street' | 'satellite';

export function readMapStyle(): MapStyle {
  return attempt('read the last map', () => choiceStorage().getItem(MAP_STYLE)) === 'satellite' ? 'satellite' : 'street';
}

export function rememberMapStyle(style: MapStyle): void {
  attempt('remember the map', () => choiceStorage().setItem(MAP_STYLE, style));
}

function attempt<T>(what: string, access: () => T): T | undefined {
  try {
    return access();
  } catch (blocked) {
    console.warn(`[remembered-choices] Could not ${what}:`, blocked);
    return undefined;
  }
}
