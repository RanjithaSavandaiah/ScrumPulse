export type RoleType = 'ScrumMaster' | 'Developer' | 'QaEngineer' | 'Cdl' | 'ProductOwner' | 'ClientStakeholder' | 'AgileCoach';
export type WorkItemType = 'UserStory' | 'Bug' | 'TaskPbi' | 'TechDebtSpike';
export type WorkItemStatus = 'Backlog' | 'InProgress' | 'PrCreated' | 'PrApproved' | 'Merged' | 'InQa' | 'Done';
export type PriorityLevel = 'Low' | 'Medium' | 'High' | 'Critical';
export type BlockerCategory = 'ClientClarification' | 'TechLeadArchitecture' | 'EnvironmentAccess' | 'ThirdPartyApi';
export type BadgeType = 'ProblemSolver' | 'TeamPlayer' | 'GoalCrusher' | 'QualityGuardian' | 'InnovationStar' | 'ClientShoutout';
export type RetroCategory = 'WentWell' | 'DidntGoWell' | 'Ideas' | 'ActionItem';
export type LeaveSlot = 'FullDay' | 'FirstHalf' | 'SecondHalf';
export type TechDebtSeverity = 'Critical' | 'High' | 'Medium' | 'Low';
export type TechDebtStatus = 'Identified' | 'InProgress' | 'Resolved';
/** By id of the criterion. */
export type QualityGateResults = Record<string, boolean>;

export interface TeamMember {
  id: string;
  name: string;
  email: string;
  role: RoleType;
  location: string;
  timeZone: string;
  avatar: string;
  activeWipLimit: number;
  teamId?: string | null;
  isActive?: boolean;
}

export interface Sprint {
  id: string;
  name: string;
  goal: string;
  startDate: string;
  endDate: string;
  isActive: boolean;
  committedStoryPoints: number;
  deliveredStoryPoints: number;
  confidenceScore: number;
  confidenceNotes?: string;
  dailyWorkingHours?: number;
}

export interface WorkItem {
  id: string;
  key: string;
  title: string;
  description: string;
  type: WorkItemType;
  status: WorkItemStatus;
  priority: PriorityLevel;
  storyPoints: number;
  assigneeId?: string;
  assigneeName?: string;
  sprintId?: string;
  teamId?: string;
  prNumber?: string;
  prUrl?: string;
  prBranch?: string;
  targetBranch?: string;
  prReviewerId?: string;
  prReviewerName?: string;
  createdAtUtc: string;
  pickedUpAtUtc?: string;
  prCreatedAtUtc?: string;
  prApprovedAtUtc?: string;
  prMergedAtUtc?: string;
  qaStartedAtUtc?: string;
  completedAtUtc?: string;
  dorAcceptanceCriteriaDefined: boolean;
  dorDependenciesIdentified: boolean;
  dorWireframeAvailable: boolean;
  dodUnitTestsPassed: boolean;
  dodPeerReviewCompleted: boolean;
  dodMergedToMaster: boolean;
  dodStagingVerified: boolean;
  isEscapedDefect: boolean;
  defectRootCause?: string;
  pickupLatencyHours?: number;
  devCycleTimeHours?: number;
  prReviewLatencyHours?: number;
  prMergeLatencyHours?: number;
  qaTestingLatencyHours?: number;
  totalCycleTimeHours?: number;
  estimatedHours?: number;
  daysInCurrentStatus?: number;
  qualityGateResults?: QualityGateResults;
  /** Key of the story or bug this item is part of. */
  parentKey?: string;
  boardState?: string;
  externalUrl?: string;
}

export interface Blocker {
  id: string;
  title: string;
  description: string;
  category: BlockerCategory;
  slaHoursLimit: number;
  workItemId?: string;
  workItemKey?: string;
  raisedById: string;
  raisedByName?: string;
  sprintId?: string;
  raisedAtUtc: string;
  resolvedAtUtc?: string;
  resolutionNotes?: string;
  isResolved: boolean;
  hoursWaiting: number;
  isSlaBreached: boolean;
  blockedHours?: number;
}

export interface DailyStandup {
  id: string;
  teamMemberId: string;
  teamMemberName: string;
  teamMemberAvatar: string;
  standupDate: string;
  yesterdaySummary: string;
  todayPlan: string;
  blockersText?: string;
  moodScore: number;
  sprintId?: string;
}

export interface TeamLeave {
  id: string;
  teamMemberId: string;
  teamMemberName: string;
  startDate: string;
  endDate: string;
  reason: string;
  leaveType: string;
  location: string;
  isApproved: boolean;
  totalDays: number;
  leaveSlot?: LeaveSlot;
  createdBy?: string;
  updatedBy?: string;
}

export interface PublicHoliday {
  id: string;
  /** Such as 2027-01-26. */
  date: string;
  name: string;
  /** Empty when everybody has the day off. */
  location: string;
}

export interface PullRequestLink {
  prNumber: string;
  prUrl: string;
}

export interface SprintCapacity {
  sprintId: string;
  sprintName: string;
  totalWorkingDays: number;
  totalTeamMembers: number;
  totalLeaveDays: number;
  totalAvailableHours: number;
  recommendedStoryPoints: number;
  committedStoryPoints: number;
  totalBlockerHours: number;
  netAvailableHours: number;
  memberBreakdown: {
    memberId: string;
    memberName: string;
    workingDays: number;
    leaveDays: number;
    availableHours: number;
    suggestedPoints: number;
    blockerHours?: number;
    netAvailableHours?: number;
    holidayDays?: number;
  }[];
}

export interface SessionState {
  isAuthenticated: boolean;
  teamId: string | null;
  role: RoleType;
  /** Only set when it is known which member it is. */
  memberName: string | null;
  isCompanyAccount?: boolean;
  /** Missing when company accounts are not set up. */
  companySignInName?: string | null;
}

export interface MonthlyFeedback {
  id: string;
  teamMemberId: string;
  teamMemberName: string;
  monthYear: string;
  scrumMasterFeedback: string;
  cdlFeedback: string;
  clientFeedback: string;
  selfReflection: string;
  smRating: number;
  happinessIndex: number;
  actionItems: string;
  nextMonthGoals: string;
  aiSynthesizedStrengths?: string;
  aiGrowthRecommendations?: string;
  aiBurnoutRiskAssessment?: string;
  createdAtUtc: string;
}

export interface RetroCard {
  id: string;
  sprintId?: string;
  category: RetroCategory;
  content: string;
  authorId?: string;
  authorName?: string;
  isAnonymous: boolean;
  upvotesCount: number;
}

export interface RetroActionItem {
  id: string;
  sprintId?: string;
  title: string;
  assigneeId?: string;
  assigneeName?: string;
  dueDate?: string;
  isCompleted: boolean;
}

export interface KudosCard {
  id: string;
  senderId: string;
  senderName: string;
  receiverId: string;
  receiverName: string;
  badge: BadgeType;
  message: string;
  reactionEmojis: Record<string, number>;
  createdAtUtc: string;
}

export interface TechDebtItem {
  id: string;
  title: string;
  description: string;
  severity: TechDebtSeverity;
  estimatedHours: number;
  status: TechDebtStatus;
  payoffSprintId?: string;
  assigneeId?: string;
  assigneeName?: string;
}

export interface TechTalkLog {
  id: string;
  topic: string;
  presenterId: string;
  presenterName?: string;
  talkDate: string;
  durationMinutes: number;
  keyTakeaways?: string;
  slidesUrl?: string;
}

export interface AiSuggestionResponse {
  level: 'Individual' | 'Project' | 'Company';
  title: string;
  summary: string;
  keyFindings: string[];
  actionableRecommendations: string[];
  riskLevel: 'Low' | 'Medium' | 'High' | 'Critical';
  generatedAtUtc: string;
  wasModelGenerated: boolean;
}

export interface CopilotChatResponse {
  answer: string;
  suggestedFollowUps: string[];
  timestampUtc: string;
}

export interface ExecutiveReport {
  sprintId: string;
  sprintName: string;
  sprintGoal: string;
  sayDoRatioPercentage: number;
  committedPoints: number;
  deliveredPoints: number;
  inFlightPoints: number;
  avgPickupLatencyHours: number;
  avgDevTimeHours: number;
  avgPrReviewHours: number;
  avgPrMergeHours: number;
  avgQaTestingHours: number;
  avgTotalCycleTimeHours: number;
  activeBlockersCount: number;
  avgBlockerResolutionHours: number;
  escapedDefectsCount: number;
  inSprintBugsCount: number;
  executiveSummaryMarkdown: string;
  totalBlockedHours?: number;
  lostStoryPointsCapacity?: number;
  blockerCapacityImpactSummary?: string;
}

export interface SprintVelocityDataPoint {
  sprintId: string;
  sprintName: string;
  startDate: string;
  endDate: string;
  committedPoints: number;
  deliveredPoints: number;
  sayDoPercentage: number;
  rollingAverageVelocity: number;
}

export interface SprintVelocityTrend {
  sprints: SprintVelocityDataPoint[];
  averageVelocity: number;
  predictabilityScore: number;
}

export interface SprintHealthFactor {
  dimension: string;
  score: number;
  weight: number;
  status: string;
  details: string;
}

export interface SprintHealth {
  sprintId: string;
  sprintName: string;
  overallScore: number;
  healthGrade: string;
  statusSummary: string;
  factors: SprintHealthFactor[];
  evaluatedAtUtc: string;
}

export interface PullRequestLog {
  id: string;
  workItemId?: string;
  workItemTitle?: string;
  authorId: string;
  authorName: string;
  reviewerId?: string;
  reviewerName?: string;
  sprintId?: string;
  sprintName?: string;
  prNumber: string;
  prTitle: string;
  prUrl: string;
  totalCommentsCount: number;
  actionableCommentsCount: number;
  reviewSummary: string;
  reviewStatus: string;
  createdAtUtc: string;
  mergedAtUtc?: string;
}

export interface DeveloperPrMetrics {
  developerId: string;
  developerName: string;
  developerRole: string;
  developerAvatar: string;
  totalPrsCreated: number;
  totalCommentsReceived: number;
  actionableCommentsReceived: number;
  actionabilityRatePercentage: number;
  avgCommentsPerPr: number;
  prs: PullRequestLog[];
}

export interface PullRequestSyncResult {
  importedCount: number;
  createdCount: number;
  updatedCount: number;
  syncedAtUtc: string;
  unmatchedAuthors: string[];
  warnings: string[];
}

export interface QualityGateCriterion {
  id: string;
  label: string;
  description?: string;
  isRequired?: boolean;
}

export interface ConfigureTeamGatesRequest {
  dorCriteria: QualityGateCriterion[];
  dodCriteria: QualityGateCriterion[];
}

export interface Team {
  id: string;
  name: string;
  slug: string;
  description: string;
  joinCode: string;
  isActive: boolean;
  createdAtUtc: string;
  dorCriteria?: QualityGateCriterion[];
  dodCriteria?: QualityGateCriterion[];
}

export interface CreateTeamRequest {
  name: string;
  description?: string;
  slug?: string;
}

export interface JoinTeamRequest {
  joinCode: string;
  displayName: string;
}

export interface SprintComparisonMetric {
  metricName: string;
  unit: string;
  valueSprintA: number;
  valueSprintB: number;
  delta: number;
  isImprovement: boolean;
  sentiment: string;
}

export interface SprintComparison {
  sprintAId: string;
  sprintAName: string;
  sprintBId: string;
  sprintBName: string;
  metrics: SprintComparisonMetric[];
  comparisonSummary: string;
}

export interface GrowthMetric {
  metricName: string;
  category: string;
  currentValue: number;
  previousValue: number;
  deltaPercent: number;
  trendDirection: 'Up' | 'Down' | 'Stable';
  unit: string;
  clientLabel: string;
  icon: string;
}

export interface SprintGrowthSnapshot {
  sprintId: string;
  sprintName: string;
  startDate: string;
  endDate: string;
  deliveredPoints: number;
  committedPoints: number;
  sayDoPercent: number;
  escapedDefects: number;
  avgPrReviewHours: number;
  blockersRaised: number;
  blockersResolved: number;
  teamMoodAvg: number;
  isRunning: boolean;
}

export interface TeamHighlight {
  icon: string;
  category: string;
  statement: string;
  sentiment: 'Positive' | 'Neutral' | 'Negative';
}

export interface TeamEngagement {
  avgMoodScore: number;
  totalKudosGiven: number;
  techTalksDelivered: number;
  techDebtItemsResolved: number;
  kudosPerSprint: number;
  techTalksPerSprint: number;
  engagementGrade: string;
}

/** Without data there is no score, and the part does not count. */
export interface GradePart {
  name: string;
  weight: number;
  score: number | null;
  explanation: string;
}

export interface TeamPerformanceSummary {
  teamName: string;
  performanceGrade: string;
  overallScore: number;
  headline: string;
  sprintsAnalyzed: number;
  evaluatedAtUtc: string;
  metrics: GrowthMetric[];
  sprintSnapshots: SprintGrowthSnapshot[];
  highlights: TeamHighlight[];
  engagement: TeamEngagement;
  gradeParts: GradePart[];
  gradeLimit: string | null;
}

export interface SprintPattern {
  id: string;
  name: string;
  state: 'Recurring' | 'Emerging' | 'Possible';
  trend: 'Improving' | 'Worsening' | 'Steady' | null;
  unit: string;
  /** From this value on it counts as a problem. */
  limit: number;
  values: { sprint: string; value: number | null }[];
  meaning: string;
  question: string;
}

export interface Overview {
  lastSyncedAtUtc: string | null;
  sprintsChecked: number;
  patternsChecked: number;
  patterns: SprintPattern[];
}

/** Position 1 is the highest. Null for somebody who was hardly there. */
export interface Measure {
  value: number;
  position: number | null;
}

export interface ItemStates {
  total: number;
  done: number;
  testing: number;
  inProgress: number;
  notStarted: number;
  removed: number;
}

export interface ReportItem {
  key: string;
  title: string;
  type: WorkItemType;
  sprint: string;
  estimatedHours: number | null;
  completedAtUtc: string | null;
  parentKey: string | null;
  /** The item it was created again as. Such an item is not counted. */
  carriedInto: string | null;
}

export interface DeveloperFigures {
  memberId: string;
  name: string;
  position: number | null;
  finished: Measure;
  estimatedHours: Measure;
  pullRequestsRaised: Measure;
  pullRequestsMerged: Measure;
  context: {
    sprintsActive: number;
    capacityHours: number;
    leaveDays: number;
    storiesAndBugsFinished: number;
    neededBugfix: number;
    pullRequestsOpen: number;
    pullRequestsAbandoned: number;
    reviewsGiven: number;
    reviewWaitHours: number | null;
    cycleTimeHours: number | null;
    kudosReceived: number;
  };
  stories: ItemStates;
  bugs: ItemStates;
  finishedPerSprint: number[];
  items: ReportItem[];
}

/** Of the whole squad, without names. */
export interface SquadFigures {
  /** Of the commitment. Null when nothing was committed. */
  deliveredPercent: number | null;
  deliveredPoints: number;
  storiesDelivered: number;
  bugsFixed: number;
  bugsFromProduction: number;
  leadTimeDays: number | null;
  cycleTimeHours: number | null;
  reviewWaitHours: number | null;
  blockersInTime: number;
  blockersTotal: number;
}

export interface SquadResults {
  overall: SquadFigures;
  /** The two halves of the period, to see whether something changed. Null with fewer than two sprints. */
  earlier: SquadFigures | null;
  later: SquadFigures | null;
  sprints: { name: string; goal: string; committedPoints: number; deliveredPoints: number; storiesDelivered: number; bugsFixed: number }[];
  delivered: { key: string; title: string; type: WorkItemType; sprint: string; completedAtUtc: string | null }[];
}

export interface DeveloperReport {
  squadName: string;
  sprints: { id: string; name: string; startDate: string; endDate: string }[];
  runningSprint: string | null;
  firstDay: string;
  lastDay: string;
  squad: SquadResults;
  developers: DeveloperFigures[];
  carriedOver: number;
  withoutEstimate: number;
  lastSyncedAtUtc: string | null;
  generatedAtUtc: string;
}
