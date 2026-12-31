import { Signal, Type, WritableSignal } from '@angular/core';
import { SquadHarness } from '../testing/squad-harness.spec';
import { AddBlockerModalComponent } from './blockers/components/add-blocker-modal/add-blocker-modal.component';
import { ResolveBlockerModalComponent } from './blockers/components/resolve-blocker-modal/resolve-blocker-modal.component';
import { BookLeaveModalComponent } from './capacity/components/book-leave-modal/book-leave-modal.component';
import { GiveKudosModalComponent } from './kudos/components/give-kudos-modal/give-kudos-modal.component';
import { AddRetroCardModalComponent } from './retro/components/add-retro-card-modal/add-retro-card-modal.component';
import { RecordFeedbackModalComponent } from './reviews/components/record-feedback-modal/record-feedback-modal.component';
import { LogStandupModalComponent } from './standup/components/log-standup-modal/log-standup-modal.component';
import { TechDebtModalComponent } from './tech-hub/components/tech-debt-modal/tech-debt-modal.component';
import { TechTalkModalComponent } from './tech-hub/components/tech-talk-modal/tech-talk-modal.component';
import { AddWorkItemModalComponent } from './work-items/components/add-work-item-modal/add-work-item-modal.component';
import { EditSprintModalComponent } from './work-items/components/edit-sprint-modal/edit-sprint-modal.component';

const MEMBERS = [
  { id: 'm1', name: 'Anna', role: 'Developer' },
  { id: 'm2', name: 'Bob', role: 'QaEngineer' }
];

const withoutId = ({ id: _, ...rest }: Record<string, unknown>) => rest;

/** The parts every form dialog shares. */
interface FormDialog {
  validationError: WritableSignal<string | null>;
  isSubmitting: Signal<boolean>;
  save?: { subscribe(next: (value: never) => void): unknown };
  resolve?: { subscribe(next: (value: never) => void): unknown };
}

describe('Opening a dialog on an existing record', () => {
  let squad: SquadHarness;

  beforeEach(() => (squad = new SquadHarness()));

  /** Presses save without changing anything and returns what would be stored. */
  function resave<T>(type: Type<T>, inputs: Record<string, unknown>, submit: (dialog: T) => void): Record<string, unknown> {
    const { component } = squad.render(type, inputs);
    const dialog = component as FormDialog;
    let saved: Record<string, unknown> = {};
    dialog.save!.subscribe(value => (saved = value));
    submit(component);
    expect(dialog.validationError()).toBeNull();
    return saved;
  }

  it('keeps the category of a blocker', () => {
    for (const category of ['ClientClarification', 'TechLeadArchitecture', 'EnvironmentAccess', 'ThirdPartyApi'] as const) {
      const editBlocker = { id: 'b1', title: 'VPN', description: 'No access', category, slaHoursLimit: 8, blockedHours: 3 };
      expect(resave(AddBlockerModalComponent, { editBlocker }, dialog => dialog.onSubmit())).toEqual({ title: 'VPN', description: 'No access', category, slaHoursLimit: 8, blockedHours: 3 });
    }
  });

  it('fills in what an old blocker is missing', () => {
    expect(squad.render(AddBlockerModalComponent, { editBlocker: { id: 'b1' } }).component.blocker()).toEqual({ title: '', description: '', category: 'ClientClarification', slaHoursLimit: 4, blockedHours: 0 });
  });

  it('keeps the type and priority of a work item', () => {
    for (const type of ['UserStory', 'Bug', 'TaskPbi', 'TechDebtSpike'] as const) {
      const editItem = { id: 'w1', title: 'Login', description: 'Text\n\n**Acceptance Criteria (DoR):**\nWorks', type, priority: 'High', assigneeId: 'm1', sprintId: 's1', parentKey: 'SP-9', estimatedHours: 4 };
      const saved = resave(AddWorkItemModalComponent, { editItem }, dialog => dialog.onSubmit());
      expect(saved).toEqual({ title: 'Login', description: 'Text', acceptanceCriteria: 'Works', type, priority: 'High', storyPoints: 3, assigneeId: 'm1', sprintId: 's1', parentKey: 'SP-9', estimatedHours: 4 });
    }

    const { component } = squad.render(AddWorkItemModalComponent, { editItem: { id: 'w1' } });
    expect(component.item()).toEqual(jasmine.objectContaining({ title: '', description: '', acceptanceCriteria: '', estimatedHours: null, assigneeId: '', sprintId: '', parentKey: '' }));
    expect([component.item().type, component.item().priority]).toEqual(['UserStory', 'Medium']);
  });

  it('keeps the category and author of a retro card', () => {
    for (const category of ['WentWell', 'DidntGoWell', 'Ideas'] as const) {
      const editingCard = { id: 'c1', content: 'Card', category, authorId: 'm1' };
      expect(resave(AddRetroCardModalComponent, { editingCard }, dialog => dialog.onSubmit())).toEqual({ category, content: 'Card', authorId: 'm1', isAnonymous: false });
    }
    expect(squad.render(AddRetroCardModalComponent, { editingCard: { id: 'c1', isAnonymous: true } }).component.card()).toEqual({ category: 'WentWell', authorId: '', content: '', isAnonymous: true });
  });

  it('keeps a leave booking, repairing an end before its start', () => {
    const editLeave = { id: 'l1', teamMemberId: 'm1', startDate: '2026-03-02T00:00:00Z', endDate: '2026-03-01T00:00:00Z', leaveSlot: 'FirstHalf', reason: 'Dentist', leaveType: 'Sick Leave' };
    expect(resave(BookLeaveModalComponent, { editLeave }, dialog => dialog.onConfirmSubmit())).toEqual({ teamMemberId: 'm1', startDate: '2026-03-02', endDate: '2026-03-02', leaveSlot: 'FirstHalf', reason: 'Dentist', leaveType: 'Sick Leave' });

    const { component } = squad.render(BookLeaveModalComponent, { editLeave: { id: 'l1', teamMemberId: 'm1' } });
    expect(component.isEditMode).toBeTrue();
    expect(component.leave()).toEqual(jasmine.objectContaining({ leaveSlot: 'FullDay', reason: '', leaveType: 'Privilege Leave' }));
    expect(component.leave().endDate).toBe(component.leave().startDate);
  });

  it('keeps a standup', () => {
    const editStandup = { id: 'd1', teamMemberId: 'm1', yesterdaySummary: 'A', todayPlan: 'B', blockersText: 'C', moodScore: 2 };
    expect(resave(LogStandupModalComponent, { editStandup }, dialog => dialog.onSubmit())).toEqual({ teamMemberId: 'm1', yesterdaySummary: 'A', todayPlan: 'B', blockersText: 'C', moodScore: 2 });
    expect(squad.render(LogStandupModalComponent, { editStandup: { id: 'd1', teamMemberId: 'm1' } }).component.standup()).toEqual({ teamMemberId: 'm1', yesterdaySummary: '', todayPlan: '', blockersText: 'None', moodScore: 5 });
  });

  it('keeps a review', () => {
    const editFeedback = { id: 'f1', teamMemberId: 'm1', monthYear: '2026-01', scrumMasterFeedback: 'A', cdlFeedback: 'B', clientFeedback: 'C', selfReflection: 'D', smRating: 3, happinessIndex: 2, actionItems: 'E', nextMonthGoals: 'F' };
    const { id: _, ...expected } = editFeedback;
    expect(resave(RecordFeedbackModalComponent, { editFeedback }, dialog => dialog.onSubmit())).toEqual(expected);
    expect(squad.render(RecordFeedbackModalComponent, { editFeedback: { id: 'f1' } }).component.feedback()).toEqual(jasmine.objectContaining({ teamMemberId: '', scrumMasterFeedback: '', smRating: 5, happinessIndex: 5 }));
  });

  it('keeps tech debt and tech talks', () => {
    const techDebt = { id: 't1', title: 'Old lib', description: 'x', severity: 'High', estimatedHours: 3, status: 'InProgress', payoffSprintId: 's1', assigneeId: 'm1' };
    expect(resave(TechDebtModalComponent, { techDebt }, dialog => dialog.onSubmit())).toEqual(withoutId(techDebt));
    expect(squad.render(TechDebtModalComponent, { techDebt: { id: 't1' } }).component.debt()).toEqual(jasmine.objectContaining({ title: '', severity: 'Medium', estimatedHours: 8, status: 'Identified', assigneeId: '' }));

    const techTalk = { id: 'x1', topic: 'Signals', presenterId: 'm1', talkDate: '2026-01-05T00:00:00.000Z', durationMinutes: 45, keyTakeaways: 'y', slidesUrl: 'https://example.com' };
    expect(resave(TechTalkModalComponent, { techTalk }, dialog => dialog.onSubmit())).toEqual(withoutId(techTalk));
    expect(squad.render(TechTalkModalComponent, { techTalk: { id: 'x1' } }).component.talk()).toEqual(jasmine.objectContaining({ topic: '', presenterId: '', durationMinutes: '30', slidesUrl: '' }));
  });

  it('offers only statuses the server accepts for tech debt', () => {
    expect(squad.render(TechDebtModalComponent).component.statuses.map(status => status.value)).toEqual(['Identified', 'InProgress', 'Resolved']);
  });

  it('asks to delete only a record that exists', () => {
    for (const [type, input] of [[AddBlockerModalComponent, 'editBlocker'], [BookLeaveModalComponent, 'editLeave'], [LogStandupModalComponent, 'editStandup'], [RecordFeedbackModalComponent, 'editFeedback'], [TechDebtModalComponent, 'techDebt'], [TechTalkModalComponent, 'techTalk']] as [Type<{ delete: { subscribe: (next: (id: string) => void) => unknown }; onDelete: () => void }>, string][]) {
      const deleted: string[] = [];
      for (const record of [null, { id: 'r1', title: 'x', topic: 'x' }]) {
        const { component } = squad.render(type, { [input]: record });
        component.delete.subscribe(id => deleted.push(id));
        component.onDelete();
      }
      expect(deleted).toEqual(['r1']);
    }
  });

  it('confirms before deleting a work item or a sprint', () => {
    const deleted: string[] = [];
    const item = squad.render(AddWorkItemModalComponent, { editItem: { id: 'w1', title: 'x' } }).component;
    item.delete.subscribe(id => deleted.push(id));
    item.onDeletePrompt();
    expect(item.showDeleteConfirm()).toBeTrue();
    item.onCancelDelete();
    expect(item.showDeleteConfirm()).toBeFalse();
    item.onConfirmDelete();
    squad.render(AddWorkItemModalComponent).component.onConfirmDelete();

    const sprint = squad.render(EditSprintModalComponent, { sprint: { id: 's1', name: 'One' } }).component;
    sprint.delete.subscribe(id => deleted.push(id));
    sprint.onDelete();
    expect(sprint.showDeleteConfirm()).toBeTrue();
    sprint.onCancelDeleteSprint();
    expect(sprint.showDeleteConfirm()).toBeFalse();
    sprint.onConfirmDeleteSprint();

    const unsaved = squad.render(EditSprintModalComponent).component;
    unsaved.onDelete();
    unsaved.onConfirmDeleteSprint();
    expect(unsaved.showDeleteConfirm()).toBeFalse();
    expect(deleted).toEqual(['w1', 's1']);
  });
});

describe('Defaults and helpers in dialogs', () => {
  let squad: SquadHarness;

  beforeEach(() => (squad = new SquadHarness()));

  it('fall back to the squad roster and pick somebody', () => {
    squad.load({ members: MEMBERS });

    expect(squad.render(BookLeaveModalComponent).component.leave().teamMemberId).toBe('m1');
    expect(squad.render(LogStandupModalComponent).component.standup().teamMemberId).toBe('m1');
    expect(squad.render(RecordFeedbackModalComponent).component.feedback().teamMemberId).toBe('m1');
    expect(squad.render(TechTalkModalComponent).component.talk().presenterId).toBe('m1');
    expect(squad.render(GiveKudosModalComponent).component.kudos()).toEqual(jasmine.objectContaining({ senderId: 'm1', receiverId: 'm2' }));
    expect(squad.render(GiveKudosModalComponent, { members: [MEMBERS[0]] }).component.kudos().receiverId).toBe('m1');
    expect(squad.render(AddWorkItemModalComponent).component.teamMembers.length).toBe(2);
    expect(squad.render(AddWorkItemModalComponent, { members: [MEMBERS[0]] }).component.teamMembers.length).toBe(1);
  });

  it('leave the person empty when there is no roster', () => {
    for (const type of [BookLeaveModalComponent, LogStandupModalComponent, RecordFeedbackModalComponent, TechTalkModalComponent, GiveKudosModalComponent]) {
      expect(() => squad.render(type as Type<unknown>)).not.toThrow();
    }
    expect(squad.render(GiveKudosModalComponent).component.kudos().senderId).toBe('');
  });

  it('join several standup answers into one', () => {
    const { component } = squad.render(LogStandupModalComponent);
    component.appendYesterday('A');
    component.appendYesterday('B');
    component.appendToday('C');
    component.appendToday('D');

    expect([component.standup().yesterdaySummary, component.standup().todayPlan, component.isEditMode]).toEqual(['A; B', 'C; D', false]);
  });

  it('keep leave dates and half days consistent', () => {
    const { component } = squad.render(BookLeaveModalComponent);
    component.fields.startDate().value.set('2026-03-02');
    component.applyDuration(3);
    expect([component.leave().endDate, component.selectedDurationDays]).toEqual(['2026-03-04', 3]);

    component.fields.startDate().value.set('2026-03-10');
    expect([component.isInvalidDateRange, component.selectedDurationDays, component.canSubmit]).toEqual([true, 0, false]);
    component.onStartDateChange();
    expect([component.leave().endDate, component.selectedDurationDays]).toEqual(['2026-03-10', 1]);

    component.onStartDateChange();
    expect(component.leave().endDate).toBe('2026-03-10');

    component.applyHalfDay('SecondHalf');
    expect(component.selectedDurationDays).toBe(0.5);
    component.onSelectSlot('FullDay');
    component.fields.endDate().value.set('');
    expect([component.isInvalidDateRange, component.selectedDurationDays]).toEqual([false, 1]);
    component.fields.startDate().value.set('');
    component.applyDuration(1);
    expect(component.leave().endDate).toBe(new Date().toISOString().slice(0, 10));
    expect(component.sprintDailyHours).toBe(8.5);
  });

  it('use a blocker preset, and suggest the hours it has been waiting', () => {
    const { component } = squad.render(AddBlockerModalComponent);
    component.applyPreset('No access');
    expect(component.blocker().title).toBe('No access');
    expect(component.blocker().description).not.toBe('');

    const hours = (blocker: object) => squad.render(ResolveBlockerModalComponent, { blocker: { id: 'b1', title: 'x', category: 'EnvironmentAccess', ...blocker } }).component.resolution().blockedHours;
    expect([hours({ blockedHours: 5, hoursWaiting: 9 }), hours({ hoursWaiting: 2.26 }), hours({ hoursWaiting: 0 })]).toEqual([5, 2.3, 0]);
  });

  it('choose the sprint and hours of a new work item', () => {
    squad.load({ sprints: [{ id: 's1', name: 'One', isActive: true }] });
    const { component } = squad.render(AddWorkItemModalComponent);
    expect([component.item().sprintId, component.availableSprints.length]).toEqual(['s1', 1]);
    expect(squad.render(AddWorkItemModalComponent, { defaultSprintId: 's9', sprints: [{ id: 's9', name: 'Nine' }] }).component.item().sprintId).toBe('s9');

    component.selectStoryPoints(8);
    expect(component.item().estimatedHours).toBe(12);
    component.fields.estimatedHours().value.set(null);
    component.selectStoryPoints(5);
    expect(component.item().estimatedHours as unknown as number).toBe(20);
    component.fields.estimatedHours().value.set(0);
    component.selectStoryPoints(4);
    expect(component.item().estimatedHours as unknown as number).toBe(16);
    component.onApplyMatrixEstimation({ points: 2, hours: 6 });
    expect([component.item().storyPoints, component.item().estimatedHours]).toEqual([2, 6]);

    component.item.update(item => ({ ...item, title: 'Bug', type: 'Bug', estimatedHours: null }));
    component.onSubmit();
    expect(component.validationError()).toBeNull();
  });
});
