import {
  BadgeType,
  BlockerCategory,
  LeaveSlot,
  PriorityLevel,
  QualityGateResults,
  RetroCategory,
  RoleType,
  TechDebtSeverity,
  TechDebtStatus,
  WorkItemType
} from './scrum.models';

export interface WorkItemRequest {
  title: string;
  description: string;
  type: WorkItemType;
  priority: PriorityLevel;
  storyPoints: number;
  estimatedHours: number | null;
  sprintId: string | null;
  assigneeId: string | null;
  parentKey: string | null;
}

export interface QualityGatesRequest {
  dorAcceptanceCriteria: boolean;
  dorDependencies: boolean;
  dorWireframe: boolean;
  dodUnitTests: boolean;
  dodPeerReview: boolean;
  dodMergedToMaster: boolean;
  dodStagingVerified: boolean;
  customCriteriaChecks?: QualityGateResults;
}

export interface BlockerRequest {
  title: string;
  description: string;
  category: BlockerCategory;
  slaHoursLimit: number;
  blockedHours: number;
  sprintId?: string;
  raisedById?: string;
}

export interface StandupRequest {
  teamMemberId: string;
  yesterdaySummary: string;
  todayPlan: string;
  blockersText: string;
  moodScore: number;
  sprintId?: string;
}

export interface LeaveRequest {
  teamMemberId: string;
  startDate: string;
  endDate: string;
  leaveSlot: LeaveSlot;
  reason: string;
  leaveType: string;
  location?: string;
  createdBy?: RoleType;
}

export interface HolidaysRequest {
  location: string;
  days: { date: string; name: string }[];
}

export interface ReviewRequest {
  teamMemberId: string;
  monthYear: string;
  scrumMasterFeedback: string;
  cdlFeedback: string;
  clientFeedback: string;
  selfReflection: string;
  smRating: number;
  happinessIndex: number;
  actionItems: string;
  nextMonthGoals: string;
}

export interface RetroCardRequest {
  category: RetroCategory;
  content: string;
  authorId: string | null;
  isAnonymous: boolean;
  sprintId?: string;
}

export interface RetroActionRequest {
  title: string;
  assigneeId: string | null;
  dueDate: string | null;
  sprintId?: string;
  isCompleted?: boolean;
}

export interface KudosRequest {
  senderId: string;
  receiverId: string;
  badge: BadgeType;
  message: string;
}

export interface TechDebtRequest {
  title: string;
  description: string;
  severity: TechDebtSeverity;
  estimatedHours: number;
  status: TechDebtStatus;
  payoffSprintId: string | null;
  assigneeId: string | null;
}

export interface TechTalkRequest {
  topic: string;
  presenterId: string;
  talkDate: string;
  durationMinutes: number;
  keyTakeaways: string;
  slidesUrl: string | null;
}

export interface PullRequestLogRequest {
  workItemId: string | null;
  authorId: string;
  reviewerId: string | null;
  sprintId: string | null;
  prNumber: string;
  prTitle: string;
  prUrl: string;
  totalCommentsCount: number;
  actionableCommentsCount: number;
  reviewSummary: string;
  reviewStatus: string;
}
