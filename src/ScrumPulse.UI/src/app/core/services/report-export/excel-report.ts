import { WorkItem } from '../../models/scrum.models';
import { getBadgeLabel } from '../../utils/format-utils';
import { ReportData, fileNameFor } from './report-data';

const PERCENTAGE_FACTOR = 100;

export function buildWorkItemsRows(workItems: WorkItem[], memberLabel: string) {
  return workItems.map(item => ({
    'Key': item.key,
    'Title': item.title,
    'Type': String(item.type),
    'Priority': String(item.priority),
    'Story Points': item.storyPoints,
    'Status': String(item.status),
    'Assignee': item.assigneeName || memberLabel,
    'PR Number': item.prNumber || 'N/A',
    'PR Branch': item.prBranch || 'N/A',
    'Target Branch': item.targetBranch || 'main',
    'Created At': item.createdAtUtc ? new Date(item.createdAtUtc).toLocaleString() : '',
    'Picked Up At': item.pickedUpAtUtc ? new Date(item.pickedUpAtUtc).toLocaleString() : '',
    'PR Created At': item.prCreatedAtUtc ? new Date(item.prCreatedAtUtc).toLocaleString() : '',
    'PR Approved At': item.prApprovedAtUtc ? new Date(item.prApprovedAtUtc).toLocaleString() : '',
    'PR Merged At': item.prMergedAtUtc ? new Date(item.prMergedAtUtc).toLocaleString() : '',
    'QA Started At': item.qaStartedAtUtc ? new Date(item.qaStartedAtUtc).toLocaleString() : '',
    'Completed At': item.completedAtUtc ? new Date(item.completedAtUtc).toLocaleString() : '',
    'Pickup Latency (Hours)': item.pickupLatencyHours ?? 'N/A',
    'Dev Cycle Time (Hours)': item.devCycleTimeHours ?? 'N/A',
    'PR Review Latency (Hours)': item.prReviewLatencyHours ?? 'N/A',
    'PR Merge Latency (Hours)': item.prMergeLatencyHours ?? 'N/A',
    'QA Testing Latency (Hours)': item.qaTestingLatencyHours ?? 'N/A',
    'Total Cycle Time (Hours)': item.totalCycleTimeHours ?? 'N/A',
    'DoR Criteria Defined': item.dorAcceptanceCriteriaDefined ? 'Yes' : 'No',
    'DoD Unit Tests Passed': item.dodUnitTestsPassed ? 'Yes' : 'No',
    'DoD Peer Review Done': item.dodPeerReviewCompleted ? 'Yes' : 'No',
    'DoD Merged to Master': item.dodMergedToMaster ? 'Yes' : 'No',
    'DoD Staging Verified': item.dodStagingVerified ? 'Yes' : 'No',
    'Escaped Defect': item.isEscapedDefect ? 'YES' : 'NO'
  }));
}

export async function saveExcelReport(data: ReportData): Promise<void> {
  // Loaded on demand, the library is large.
  const XLSX = await import('xlsx');
  const workbook = XLSX.utils.book_new();

  const totalPoints = data.workItems.reduce((sum, item) => sum + (item.storyPoints || 0), 0);
  const donePoints = data.workItems.filter(item => String(item.status).toLowerCase().includes('done'))
    .reduce((sum, item) => sum + (item.storyPoints || 0), 0);
  const totalPrs = data.prLogs.length;
  const totalComments = data.prLogs.reduce((sum, pullRequest) => sum + (pullRequest.totalCommentsCount || 0), 0);
  const actionableComments = data.prLogs.reduce((sum, pullRequest) => sum + (pullRequest.actionableCommentsCount || 0), 0);
  const actionabilityRate = totalComments > 0 ? `${Math.round((actionableComments / totalComments) * PERCENTAGE_FACTOR)}%` : '0%';
  const totalLeaveDays = data.leaves.reduce((sum, leave) => sum + (leave.totalDays || 0), 0);
  const totalTalkMinutes = data.techTalks.reduce((sum, talk) => sum + (talk.durationMinutes || 0), 0);

  const summaryData = [
    ['ScrumPulse report'],
    ['Generated At (UTC)', new Date().toISOString()],
    ['Member', data.memberLabel],
    ['Period', data.scopeLabel],
    [''],
    ['Summary', 'VALUE'],
    ['Work items', data.workItems.length],
    ['Story points', totalPoints],
    ['Delivered Story Points', donePoints],
    ['Say-Do', totalPoints > 0 ? `${Math.round((donePoints / totalPoints) * PERCENTAGE_FACTOR)}%` : '0%'],
    ['Pull requests', totalPrs],
    ['Review comments', totalComments],
    ['Actionable comments', actionableComments],
    ['Actionable share', actionabilityRate],
    ['Daily Standups Expected (Not on Leave)', `${data.standupCompliance.expectedDays} updates`],
    ['Daily Standups Logged', `${data.standupCompliance.loggedDays} updates`],
    ['Missed Daily Standups / Updates', `${data.standupCompliance.missedDays} missed`],
    ['Standups logged (%)', `${data.standupCompliance.complianceRate}%`],
    ['Missed on', data.standupCompliance.missedDates.length > 0 ? data.standupCompliance.missedDates.join(', ') : 'None'],
    ['Leave entries', data.leaves.length],
    ['Days of leave', `${totalLeaveDays} days`],
    ['1:1 reviews', data.reviews.length],
    ['Kudos', data.kudos.length],
    ['Tech talks', data.techTalks.length],
    ['Tech talk minutes', `${totalTalkMinutes} mins`]
  ];
  const wsSummary = XLSX.utils.aoa_to_sheet(summaryData);
  XLSX.utils.book_append_sheet(workbook, wsSummary, 'Overview Summary');

  const workItemsRows = buildWorkItemsRows(data.workItems, data.memberLabel);
  const wsWorkItems = XLSX.utils.json_to_sheet(workItemsRows.length > 0 ? workItemsRows : [{ 'Info': 'No work items found for this selection' }]);
  XLSX.utils.book_append_sheet(workbook, wsWorkItems, 'Work Items');

  const prRows = data.prLogs.map(pullRequest => ({
    'PR Number': pullRequest.prNumber,
    'Title': pullRequest.prTitle,
    'Author': pullRequest.authorName,
    'Sprint': pullRequest.sprintName || 'Current Sprint',
    'Total Comments': pullRequest.totalCommentsCount,
    'Actionable Comments': pullRequest.actionableCommentsCount,
    'Actionability %': pullRequest.totalCommentsCount > 0 ? `${Math.round((pullRequest.actionableCommentsCount / pullRequest.totalCommentsCount) * PERCENTAGE_FACTOR)}%` : '0%',
    'Status': pullRequest.reviewStatus,
    'Review Summary & Notes': pullRequest.reviewSummary,
    'Created Date': pullRequest.createdAtUtc ? new Date(pullRequest.createdAtUtc).toLocaleDateString() : ''
  }));
  const wsPrs = XLSX.utils.json_to_sheet(prRows.length > 0 ? prRows : [{ 'Info': 'No pull requests logged for this selection' }]);
  XLSX.utils.book_append_sheet(workbook, wsPrs, 'Pull Requests & Reviews');

  const loggedStandupRows = data.standups.map(standup => ({
    'Date': standup.standupDate ? new Date(standup.standupDate).toLocaleDateString() : '',
    'Member': standup.teamMemberName,
    'Status': 'LOGGED',
    'Yesterday': standup.yesterdaySummary,
    'Today': standup.todayPlan,
    'Blockers': standup.blockersText || 'None',
    'Mood Score (1-5)': standup.moodScore || ''
  }));

  const missedStandupRows = data.standupCompliance.missedDates.map(mDate => ({
    'Date': new Date(mDate).toLocaleDateString(),
    'Member': data.missedBy,
    'Status': 'MISSED (Not on leave)',
    'Yesterday': 'No standup, and not on leave',
    'Today': 'MISSED UPDATE',
    'Blockers': '',
    'Mood Score (1-5)': ''
  }));

  const allStandupRows = [...loggedStandupRows, ...missedStandupRows];
  const wsStandups = XLSX.utils.json_to_sheet(allStandupRows.length > 0 ? allStandupRows : [{ 'Info': 'No standups found for this selection' }]);
  XLSX.utils.book_append_sheet(workbook, wsStandups, 'Daily Standups');

  const leaveRows = data.leaves.map(leave => ({
    'Member': leave.teamMemberName,
    'Leave Category': leave.leaveType,
    'Slot': leave.leaveSlot === 'FirstHalf' ? '1st Half' : (leave.leaveSlot === 'SecondHalf' ? '2nd Half' : 'Full Day'),
    'Start Date': leave.startDate ? new Date(leave.startDate).toLocaleDateString() : '',
    'End Date': leave.endDate ? new Date(leave.endDate).toLocaleDateString() : '',
    'Total Working Days': leave.totalDays,
    'Approval Status': leave.isApproved ? 'Approved' : 'Pending',
    'Reason': leave.reason || 'Planned Timeoff'
  }));
  const wsLeaves = XLSX.utils.json_to_sheet(leaveRows.length > 0 ? leaveRows : [{ 'Info': 'No leave records for this selection' }]);
  XLSX.utils.book_append_sheet(workbook, wsLeaves, 'Capacity & Leaves');

  const reviewRows = data.reviews.map(review => ({
    'Team Member': review.teamMemberName,
    'Review Month': review.monthYear,
    'SM Rating (1-5)': review.smRating,
    'Happiness Index (1-5)': review.happinessIndex,
    'Scrum Master Feedback': review.scrumMasterFeedback,
    'CDL Feedback': review.cdlFeedback,
    'Self Reflection': review.selfReflection,
    'Action Items Agreed': review.actionItems,
    'Next Month Goals': review.nextMonthGoals
  }));
  const wsReviews = XLSX.utils.json_to_sheet(reviewRows.length > 0 ? reviewRows : [{ 'Info': 'No 1:1 monthly feedback reviews for this selection' }]);
  XLSX.utils.book_append_sheet(workbook, wsReviews, '1on1 Monthly Feedback');

  const kudosRows = data.kudos.map(kudosCard => ({
    'Recipient': kudosCard.receiverName || data.memberLabel,
    'Sender': kudosCard.senderName || 'Team Member',
    'Award Category': getBadgeLabel(kudosCard.badge),
    'Kudos Message': kudosCard.message,
    'Date': kudosCard.createdAtUtc ? new Date(kudosCard.createdAtUtc).toLocaleDateString() : ''
  }));
  const wsKudos = XLSX.utils.json_to_sheet(kudosRows.length > 0 ? kudosRows : [{ 'Info': 'No kudos recognitions found for this selection' }]);
  XLSX.utils.book_append_sheet(workbook, wsKudos, 'Kudos');

  const techTalkRows = data.techTalks.map(talk => ({
    'Topic & Subject': talk.topic,
    'Presenter': talk.presenterName || data.memberLabel,
    'Date Delivered': talk.talkDate ? new Date(talk.talkDate).toLocaleDateString() : '',
    'Duration (Minutes)': talk.durationMinutes,
    'Key Takeaways / Architecture Notes': talk.keyTakeaways || ''
  }));
  const wsTechTalks = XLSX.utils.json_to_sheet(techTalkRows.length > 0 ? techTalkRows : [{ 'Info': 'No tech talks hosted for this selection' }]);
  XLSX.utils.book_append_sheet(workbook, wsTechTalks, 'Tech talks');

  const blockerRows = data.blockers.map(blocker => ({
    'Summary': blocker.title,
    'Category': blocker.category,
    'Blocked Hours': blocker.blockedHours || 0,
    'SLA Target (Hours)': blocker.slaHoursLimit,
    'Status': blocker.isResolved ? 'Resolved' : 'Active',
    'Hours Waiting': blocker.hoursWaiting,
    'Resolution Actions': blocker.resolutionNotes || '',
    'Reporter': blocker.raisedByName || 'Team Member'
  }));
  const wsBlockers = XLSX.utils.json_to_sheet(blockerRows.length > 0 ? blockerRows : [{ 'Info': 'No blockers recorded for this selection' }]);
  XLSX.utils.book_append_sheet(workbook, wsBlockers, 'Blockers');

  XLSX.writeFile(workbook, fileNameFor(data, 'xlsx'));
}
