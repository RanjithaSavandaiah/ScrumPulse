import { QualityGateCriterion } from '../models/scrum.models';

/** Used until a squad has agreed on its own Definition of Ready. */
export const DEFAULT_DOR_CRITERIA: QualityGateCriterion[] = [
  { id: 'dor-ac', label: 'Acceptance criteria are clear', description: 'The Product Owner has checked them', isRequired: true },
  { id: 'dor-dep', label: 'Dependencies are known', description: 'Nothing we need from others is missing', isRequired: true },
  { id: 'dor-wireframe', label: 'Design is attached', description: 'A wireframe, API or diagram, if it needs one', isRequired: false },
  { id: 'dor-points', label: 'Story is estimated', description: 'The team agrees on the points', isRequired: true }
];

export const DEFAULT_DOD_CRITERIA: QualityGateCriterion[] = [
  { id: 'dod-tests', label: 'Tests pass', description: 'In CI, including new tests', isRequired: true },
  { id: 'dod-review', label: 'Code is reviewed', description: 'By at least one person, comments are resolved', isRequired: true },
  { id: 'dod-master', label: 'Merged', description: 'Into the branch that is deployed', isRequired: true },
  { id: 'dod-staging', label: 'Tested on staging', description: 'By somebody other than the developer', isRequired: true },
  { id: 'dod-docs', label: 'Documentation is updated', description: 'If something changed for others', isRequired: false }
];
