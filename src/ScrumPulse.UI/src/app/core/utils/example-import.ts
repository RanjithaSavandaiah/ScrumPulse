import { Sprint, TeamMember } from '../models/scrum.models';
import { isDeliveryRole } from './format-utils';
import { writeCsv } from './csv';
import { ImportKind } from './mask-import';

const DAY = 86_400_000;

/**
 * A file as it could come from Azure DevOps, with people and a sprint of this squad. Also with what should not leave the
 * computer: descriptions, tags, and somebody from another company.
 */
export function exampleImport(kind: ImportKind, members: readonly TeamMember[], sprints: readonly Sprint[]): File {
  const [first = 'Anna Berg', second = first] = members.filter(member => isDeliveryRole(member.role)).map(member => member.name);
  const sprint = sprints.find(({ isActive }) => isActive)?.name ?? 'Sprint 1';
  const daysAgo = (days: number) => new Date(Date.now() - days * DAY).toISOString().slice(0, 10);

  const rows = kind === 'work-items'
    ? [
        ['ID', 'Work Item Type', 'Title', 'State', 'Assigned To', 'Iteration Path', 'Story Points', 'Original Estimate', 'Parent', 'Priority', 'Created Date', 'Activated Date', 'Closed Date', 'Tags', 'Description'],
        ['8101', 'User Story', 'Invoice for Contoso Ltd', 'Active', `${first} <first@example.com>`, `Web Shop\\${sprint}`, '5', '20', '', '1', daysAgo(9), daysAgo(6), '', 'contoso', 'Call Mr Smith at Contoso first'],
        ['8102', 'Task', 'Create the invoice', 'Closed', first, `Web Shop\\${sprint}`, '', '8', '8101', '2', daysAgo(8), daysAgo(6), daysAgo(3), '', ''],
        ['8103', 'Bug', 'Amount is wrong, see 10.0.0.12', 'Code Review', second, `Web Shop\\${sprint}`, '3', '6', '', '1', daysAgo(4), daysAgo(3), '', 'urgent', 'Password is in the log'],
        ['8104', 'User Story', 'Discount for partners', 'Active', 'Loki', `Web Shop\\${sprint}`, '8', '', '', '3', daysAgo(9), daysAgo(5), '', '', ''],
        ['8105', 'User Story', 'Newsletter', 'New', '', 'Web Shop\\Later', '3', '', '', '4', daysAgo(2), '', '', '', '']
      ]
    : [
        ['PR Number', 'Title', 'Author', 'Reviewer', 'Sprint', 'Total Comments', 'Actionable Comments', 'Status', 'Created Date', 'URL', 'Review Summary'],
        ['#601', 'Invoice for Contoso Ltd', first, second, sprint, '12', '4', 'Merged', daysAgo(5), 'https://dev.azure.com/contoso/_git/web/pullrequest/601', 'Themes: Performance'],
        ['#602', 'Fix the amount', second, first, sprint, '6', '2', 'Changes Requested', daysAgo(2), 'https://dev.azure.com/contoso/_git/web/pullrequest/602', ''],
        ['#603', 'Discount for partners', 'Loki', first, sprint, '1', '0', 'Approved', daysAgo(1), 'https://dev.azure.com/contoso/_git/web/pullrequest/603', '']
      ];

  return new File([writeCsv(rows)], `example-${kind}.csv`, { type: 'text/csv' });
}
