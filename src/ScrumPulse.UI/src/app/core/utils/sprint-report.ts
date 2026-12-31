import { Blocker, ExecutiveReport, Sprint, WorkItem } from '../models/scrum.models';

const MAX_SAY_DO_PERCENTAGE = 100;
const PERCENTAGE_FACTOR = 100;
const LATENCY_DECIMAL_ROUNDING_FACTOR = 10;

export function buildSprintReport(active: Sprint | null, items: WorkItem[], blockers: Blocker[], activeBlockersCount: number): ExecutiveReport {
  const delivered = items.filter(item => item.status === 'Done').reduce((sum, item) => sum + item.storyPoints, 0);
  const committed = active?.committedStoryPoints ?? 0;
  const inFlight = items.filter(item => item.status !== 'Done' && item.status !== 'Backlog').reduce((sum, item) => sum + item.storyPoints, 0);

  const calcAvg = (values: (number | undefined)[]) => {
    const validNumbers = values.filter((numericValue): numericValue is number => typeof numericValue === 'number' && !isNaN(numericValue) && numericValue > 0);
    return validNumbers.length > 0 ? Math.round((validNumbers.reduce((runningSum, value) => runningSum + value, 0) / validNumbers.length) * LATENCY_DECIMAL_ROUNDING_FACTOR) / LATENCY_DECIMAL_ROUNDING_FACTOR : 0;
  };

  const avgPickup = calcAvg(items.map(item => item.pickupLatencyHours));
  const avgDev = calcAvg(items.map(item => item.devCycleTimeHours));
  const avgPrReview = calcAvg(items.map(item => item.prReviewLatencyHours));
  const avgPrMerge = calcAvg(items.map(item => item.prMergeLatencyHours));
  const avgQa = calcAvg(items.map(item => item.qaTestingLatencyHours));
  const avgTotalCycle = calcAvg(items.map(item => item.totalCycleTimeHours));

  const resolvedBlockers = blockers.filter(blocker => blocker.isResolved);
  const avgBlockerResolution = calcAvg(resolvedBlockers.map(blocker => blocker.hoursWaiting));

  const sprintBlockers = active ? blockers.filter(blocker => blocker.sprintId === active.id) : blockers;
  const totalBlockedHours = Math.round(sprintBlockers.reduce((sum, blocker) => sum + (blocker.blockedHours || 0), 0) * 10) / 10;
  const lostStoryPoints = Math.round(totalBlockedHours / 8);
  const blockerImpactText = totalBlockedHours > 0
    ? `Blockers cost ${totalBlockedHours} hours, about ${lostStoryPoints} story points.`
    : 'No hours were lost to blockers.';

  return {
    sprintId: active?.id || 'all',
    sprintName: active?.name || 'Sprint Board',
    sprintGoal: active?.goal || '',
    sayDoRatioPercentage: committed > 0 ? Math.min(MAX_SAY_DO_PERCENTAGE, Math.round((delivered / committed) * PERCENTAGE_FACTOR)) : 0,
    committedPoints: committed,
    deliveredPoints: delivered,
    inFlightPoints: inFlight,
    avgPickupLatencyHours: avgPickup,
    avgDevTimeHours: avgDev,
    avgPrReviewHours: avgPrReview,
    avgPrMergeHours: avgPrMerge,
    avgQaTestingHours: avgQa,
    avgTotalCycleTimeHours: avgTotalCycle,
    activeBlockersCount,
    avgBlockerResolutionHours: avgBlockerResolution,
    escapedDefectsCount: items.filter(item => item.isEscapedDefect).length,
    inSprintBugsCount: items.filter(item => item.type === 'Bug').length,
    totalBlockedHours,
    lostStoryPointsCapacity: lostStoryPoints,
    blockerCapacityImpactSummary: blockerImpactText,
    executiveSummaryMarkdown: `- Delivered: ${delivered} story points, ${inFlight} in progress\n- Open blockers: ${activeBlockersCount}. ${blockerImpactText}`
  };
}
