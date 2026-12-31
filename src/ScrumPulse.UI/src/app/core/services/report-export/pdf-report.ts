import { getBadgeLabel } from '../../utils/format-utils';
import { ReportData, fileNameFor } from './report-data';

const PERCENTAGE_FACTOR = 100;
const MAX_STANDUPS_PDF_PREVIEW_COUNT = 8;

/** Added by the table plugin. */
type PdfWithTables = import('jspdf').jsPDF & { lastAutoTable?: { finalY: number } };

export async function savePdfReport(data: ReportData): Promise<void> {
  const [{ jsPDF }, { autoTable }] = await Promise.all([import('jspdf'), import('jspdf-autotable')]);
  const doc: PdfWithTables = new jsPDF({
    orientation: 'portrait',
    unit: 'pt',
    format: 'a4'
  });

  const pageWidth = doc.internal.pageSize.getWidth();
  let currentY = 40;

  const checkPageBreak = (neededHeight: number) => {
    if (currentY + neededHeight > 750) {
      doc.addPage();
      currentY = 40;
    }
  };

  doc.setFillColor(15, 23, 42); // Navy Dark
  doc.rect(0, 0, pageWidth, 90, 'F');

  doc.setTextColor(255, 255, 255);
  doc.setFontSize(18);
  doc.setFont('helvetica', 'bold');
  doc.text('ScrumPulse report', 30, 45);

  doc.setFontSize(10);
  doc.setFont('helvetica', 'normal');
  doc.setTextColor(148, 163, 184);
  doc.text(`Scope: ${data.scopeLabel}  |  Target: ${data.memberLabel}`, 30, 65);
  doc.text(`Generated: ${new Date().toUTCString()}`, 30, 80);

  currentY = 110;

  const totalPoints = data.workItems.reduce((sum, item) => sum + (item.storyPoints || 0), 0);
  const donePoints = data.workItems.filter(item => String(item.status).toLowerCase().includes('done'))
    .reduce((sum, item) => sum + (item.storyPoints || 0), 0);
  const totalPrs = data.prLogs.length;
  const totalComments = data.prLogs.reduce((sum, pullRequest) => sum + (pullRequest.totalCommentsCount || 0), 0);
  const actionableComments = data.prLogs.reduce((sum, pullRequest) => sum + (pullRequest.actionableCommentsCount || 0), 0);
  const actionabilityRate = totalComments > 0 ? `${Math.round((actionableComments / totalComments) * PERCENTAGE_FACTOR)}%` : '0%';
  const totalLeaveDays = data.leaves.reduce((sum, leave) => sum + (leave.totalDays || 0), 0);

  doc.setTextColor(30, 41, 59);
  doc.setFontSize(13);
  doc.setFont('helvetica', 'bold');
  doc.text('Summary', 30, currentY);
  currentY += 15;

  autoTable(doc, {
    startY: currentY,
    head: [['Metric', 'Recorded Value', 'Note']],
    body: [
      ['Work items', `${data.workItems.length} items`, ''],
      ['Delivered / Total Story Points', `${donePoints} / ${totalPoints} Pts`, 'Target >= 85% Say-Do Ratio'],
      ['Pull Requests Created', `${totalPrs} PRs`, ''],
      ['Review comments', `${totalComments} comments`, ''],
      ['Actionable comments', `${actionableComments} comments`, `Actionability: ${actionabilityRate}`],
      ['Daily Standups Logged / Expected', `${data.standupCompliance.loggedDays} / ${data.standupCompliance.expectedDays} updates (${data.standupCompliance.complianceRate}% Rate)`, ''],
      ['Missed Daily Standups (Not on Leave)', `${data.standupCompliance.missedDays} missed updates`, data.standupCompliance.missedDays > 0 ? '' : '100% Compliant Cadence'],
      ['Planned Leave Days', `${totalLeaveDays} days`, ''],
      ['1:1 reviews', `${data.reviews.length} sessions`, ''],
      ['Kudos', `${data.kudos.length} awards`, ''],
      ['Tech Talks Delivered', `${data.techTalks.length} sessions`, '']
    ],
    theme: 'grid',
    headStyles: { fillColor: [59, 130, 246], textColor: [255, 255, 255], fontStyle: 'bold' },
    styles: { fontSize: 8.5, cellPadding: 4 }
  });

  currentY = doc.lastAutoTable!.finalY + 25;

  checkPageBreak(100);
  doc.setFontSize(12);
  doc.setFont('helvetica', 'bold');
  doc.text('1. Sprint Work Items Breakdown', 30, currentY);
  currentY += 10;

  const workItemsBody = data.workItems.map(item => [
    item.key,
    item.title.length > 26 ? item.title.substring(0, 23) + '...' : item.title,
    String(item.type),
    `${item.storyPoints} Pts`,
    String(item.status),
    item.pickedUpAtUtc ? new Date(item.pickedUpAtUtc).toLocaleDateString() : '-',
    item.completedAtUtc ? new Date(item.completedAtUtc).toLocaleDateString() : (item.totalCycleTimeHours ? `${item.totalCycleTimeHours}h` : 'In Progress')
  ]);

  autoTable(doc, {
    startY: currentY,
    head: [['Key', 'Title & Deliverable', 'Category', 'Points', 'Status', 'Picked Up', 'Completed / Cycle']],
    body: workItemsBody.length > 0 ? workItemsBody : [['-', 'No work items found for this selection', '-', '-', '-', '-', '-']],
    theme: 'striped',
    headStyles: { fillColor: [30, 41, 59], textColor: [255, 255, 255] },
    styles: { fontSize: 8, cellPadding: 4 }
  });

  currentY = doc.lastAutoTable!.finalY + 25;

  checkPageBreak(100);
  doc.setFontSize(12);
  doc.setFont('helvetica', 'bold');
  doc.text('2. Pull Requests & Review Feedback Log', 30, currentY);
  currentY += 10;

  const prsBody = data.prLogs.map(pullRequest => [
    pullRequest.prNumber,
    pullRequest.prTitle.length > 30 ? pullRequest.prTitle.substring(0, 27) + '...' : pullRequest.prTitle,
    pullRequest.authorName,
    `${pullRequest.totalCommentsCount} / ${pullRequest.actionableCommentsCount}`,
    pullRequest.totalCommentsCount > 0 ? `${Math.round((pullRequest.actionableCommentsCount / pullRequest.totalCommentsCount) * PERCENTAGE_FACTOR)}%` : '0%',
    pullRequest.reviewStatus
  ]);

  autoTable(doc, {
    startY: currentY,
    head: [['PR #', 'Title & Feature', 'Author', 'Comments (total / actionable)', 'Actionable %', 'Status']],
    body: prsBody.length > 0 ? prsBody : [['-', 'No pull requests logged for this selection', '-', '-', '-', '-']],
    theme: 'striped',
    headStyles: { fillColor: [139, 92, 246], textColor: [255, 255, 255] },
    styles: { fontSize: 8, cellPadding: 4 }
  });

  currentY = doc.lastAutoTable!.finalY + 25;

  if (data.standups.length > 0) {
    checkPageBreak(90);
    doc.setFontSize(12);
    doc.setFont('helvetica', 'bold');
    doc.text('3. Recent Daily Standups & Impediments', 30, currentY);
    currentY += 10;

    const standupsBody = data.standups.slice(0, MAX_STANDUPS_PDF_PREVIEW_COUNT).map(standup => [
      standup.standupDate ? new Date(standup.standupDate).toLocaleDateString() : '',
      standup.yesterdaySummary.length > 35 ? standup.yesterdaySummary.substring(0, 32) + '...' : standup.yesterdaySummary,
      standup.todayPlan.length > 35 ? standup.todayPlan.substring(0, 32) + '...' : standup.todayPlan,
      standup.blockersText || 'None'
    ]);

    autoTable(doc, {
      startY: currentY,
      head: [['Date', 'Completed Tasks', 'Today Plan', 'Blockers']],
      body: standupsBody,
      theme: 'striped',
      headStyles: { fillColor: [16, 185, 129], textColor: [255, 255, 255] },
      styles: { fontSize: 8, cellPadding: 4 }
    });
    currentY = doc.lastAutoTable!.finalY + 25;
  }

  if (data.standupCompliance.missedDates.length > 0) {
    checkPageBreak(90);
    doc.setFontSize(12);
    doc.setFont('helvetica', 'bold');
    doc.setTextColor(220, 38, 38);
    doc.text(`Missed Daily Standups & Updates (${data.standupCompliance.missedDays} working days missed without leave)`, 30, currentY);
    doc.setTextColor(30, 41, 59);
    currentY += 10;

    const missedBody = data.standupCompliance.missedDates.map(mDate => [
      new Date(mDate).toLocaleDateString(),
      data.memberLabel,
      'Not on Leave',
      'MISSED UPDATE',
      'Daily standup was not logged on this working day'
    ]);

    autoTable(doc, {
      startY: currentY,
      head: [['Missed Date', 'Team Member', 'Leave Status', 'Update Status', 'Notes']],
      body: missedBody,
      theme: 'striped',
      headStyles: { fillColor: [220, 38, 38], textColor: [255, 255, 255], fontStyle: 'bold' },
      styles: { fontSize: 8, cellPadding: 3.5 }
    });
    currentY = doc.lastAutoTable!.finalY + 25;
  }

  if (data.leaves.length > 0) {
    checkPageBreak(90);
    doc.setFontSize(12);
    doc.setFont('helvetica', 'bold');
    doc.text('4. Leaves & Capacity Allocation', 30, currentY);
    currentY += 10;

    const leavesBody = data.leaves.map(leave => [
      leave.teamMemberName,
      leave.leaveType,
      leave.leaveSlot === 'FirstHalf' ? '1st Half' : (leave.leaveSlot === 'SecondHalf' ? '2nd Half' : 'Full Day'),
      leave.startDate ? new Date(leave.startDate).toLocaleDateString() : '',
      leave.endDate ? new Date(leave.endDate).toLocaleDateString() : '',
      `${leave.totalDays}d`,
      leave.reason || 'Planned PTO'
    ]);

    autoTable(doc, {
      startY: currentY,
      head: [['Member', 'Leave Type', 'Slot', 'Start', 'End', 'Days', 'Reason']],
      body: leavesBody,
      theme: 'striped',
      headStyles: { fillColor: [245, 158, 11], textColor: [255, 255, 255] },
      styles: { fontSize: 8, cellPadding: 4 }
    });
    currentY = doc.lastAutoTable!.finalY + 25;
  }

  if (data.reviews.length > 0) {
    checkPageBreak(100);
    doc.setFontSize(12);
    doc.setFont('helvetica', 'bold');
    doc.text('5. 1:1 reviews & Coaching Feedback', 30, currentY);
    currentY += 10;

    const reviewsBody = data.reviews.map(review => [
      review.teamMemberName,
      review.monthYear,
      `${review.smRating} / 5`,
      `${review.happinessIndex} / 5`,
      review.scrumMasterFeedback.length > 40 ? review.scrumMasterFeedback.substring(0, 37) + '...' : review.scrumMasterFeedback,
      review.actionItems.length > 35 ? review.actionItems.substring(0, 32) + '...' : review.actionItems
    ]);

    autoTable(doc, {
      startY: currentY,
      head: [['Member', 'Month', 'SM Rating', 'Happiness', 'Feedback Summary', 'Action Items']],
      body: reviewsBody,
      theme: 'striped',
      headStyles: { fillColor: [79, 70, 229], textColor: [255, 255, 255] },
      styles: { fontSize: 8, cellPadding: 4 }
    });
    currentY = doc.lastAutoTable!.finalY + 25;
  }

  if (data.kudos.length > 0) {
    checkPageBreak(90);
    doc.setFontSize(12);
    doc.setFont('helvetica', 'bold');
    doc.text('6. Kudos Received', 30, currentY);
    currentY += 10;

    const kudosBody = data.kudos.map(kudosCard => [
      kudosCard.receiverName || data.memberLabel,
      kudosCard.senderName || 'Team Member',
      getBadgeLabel(kudosCard.badge),
      kudosCard.message.length > 45 ? kudosCard.message.substring(0, 42) + '...' : kudosCard.message,
      kudosCard.createdAtUtc ? new Date(kudosCard.createdAtUtc).toLocaleDateString() : ''
    ]);

    autoTable(doc, {
      startY: currentY,
      head: [['Recipient', 'Sender', 'Recognition Badge', 'Message', 'Date']],
      body: kudosBody,
      theme: 'striped',
      headStyles: { fillColor: [236, 72, 153], textColor: [255, 255, 255] },
      styles: { fontSize: 8, cellPadding: 4 }
    });
    currentY = doc.lastAutoTable!.finalY + 25;
  }

  if (data.techTalks.length > 0) {
    checkPageBreak(90);
    doc.setFontSize(12);
    doc.setFont('helvetica', 'bold');
    doc.text('7. Tech Talks & Knowledge Sharing Sessions', 30, currentY);
    currentY += 10;

    const talksBody = data.techTalks.map(talk => [
      talk.topic,
      talk.presenterName || data.memberLabel,
      talk.talkDate ? new Date(talk.talkDate).toLocaleDateString() : '',
      `${talk.durationMinutes} mins`,
      (talk.keyTakeaways || '').length > 45 ? (talk.keyTakeaways || '').substring(0, 42) + '...' : (talk.keyTakeaways || '')
    ]);

    autoTable(doc, {
      startY: currentY,
      head: [['Topic / Subject', 'Presenter', 'Date', 'Duration', 'Key Takeaways']],
      body: talksBody,
      theme: 'striped',
      headStyles: { fillColor: [6, 182, 212], textColor: [255, 255, 255] },
      styles: { fontSize: 8, cellPadding: 4 }
    });
    currentY = doc.lastAutoTable!.finalY + 25;
  }

  const totalPages = doc.getNumberOfPages();
  for (let pageNumber = 1; pageNumber <= totalPages; pageNumber++) {
    doc.setPage(pageNumber);
    doc.setFontSize(8);
    doc.setTextColor(148, 163, 184);
    doc.text(
      `ScrumPulse  |  Page ${pageNumber} of ${totalPages}`,
      pageWidth / 2,
      doc.internal.pageSize.getHeight() - 15,
      { align: 'center' }
    );
  }

  doc.save(fileNameFor(data, 'pdf'));
}
