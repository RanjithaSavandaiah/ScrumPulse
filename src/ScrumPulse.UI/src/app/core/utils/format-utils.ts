import { BadgeType, RoleType } from '../models/scrum.models';

const ROLE_LABELS: Record<RoleType, string> = {
  ScrumMaster: 'Scrum Master',
  Developer: 'Developer',
  QaEngineer: 'QA Engineer',
  Cdl: 'CDL',
  ProductOwner: 'Product Owner',
  ClientStakeholder: 'Product Owner',
  AgileCoach: 'Agile Coach'
};

const BADGE_LABELS: Record<BadgeType, string> = {
  ProblemSolver: 'Problem Solver',
  TeamPlayer: 'Team Player',
  GoalCrusher: 'Goal Crusher',
  QualityGuardian: 'Quality Guardian',
  InnovationStar: 'Innovation Star',
  ClientShoutout: 'Client Shoutout'
};

/** "Priya Sharma (Developer)" becomes "Priya Sharma". */
export function cleanName(name?: string | null): string {
  if (!name) return '';
  return name.replace(/\s*\([^)]*\)/g, '').trim();
}

/** "Priya Sharma" becomes "PS". */
export function getInitials(name?: string | null): string {
  if (!name) return '??';
  const cleaned = cleanName(name);
  if (!cleaned) return '??';
  const parts = cleaned.split(/\s+/).filter(Boolean);
  if (parts.length >= 2) {
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }
  return cleaned.slice(0, 2).toUpperCase();
}

/** Unknown roles are shown as they are. */
export function getRoleLabel(role?: string | null): string {
  return ROLE_LABELS[role as RoleType] ?? role ?? '';
}

/** Unknown badges are shown as they are. */
export function getBadgeLabel(badge?: string | null): string {
  return BADGE_LABELS[badge as BadgeType] ?? badge ?? 'Kudos';
}

export function isDeliveryRole(role?: string | null): boolean {
  if (!role) return false;
  const normalisedRole = role.toLowerCase().trim();
  return normalisedRole === 'developer' || normalisedRole === 'qaengineer';
}

export function isLeadershipRole(role?: string | null): boolean {
  if (!role) return false;
  const normalisedRole = role.toLowerCase().trim();
  return normalisedRole === 'scrummaster' || normalisedRole === 'cdl' || normalisedRole === 'agilecoach' || normalisedRole === 'productowner' || normalisedRole === 'clientstakeholder';
}
