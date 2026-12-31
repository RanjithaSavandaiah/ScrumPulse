import { Signal, Type, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { DialogSaves } from '../core/services/dialog-saves.service';
import { BlockerActions } from '../core/state';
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

const long = (length: number) => 'x'.repeat(length + 1);

/** The parts every form dialog shares. */
interface FormDialog {
  validationError: WritableSignal<string | null>;
  isSubmitting: Signal<boolean>;
  save?: { subscribe(next: (value: never) => void): unknown };
  resolve?: { subscribe(next: (value: never) => void): unknown };
}

interface DialogCase<T> {
  type: Type<T>;
  inputs?: Record<string, unknown>;
  submit: (dialog: T) => void;
  fill: (dialog: T) => void;
  rejects: [change: (dialog: T) => void, message: string][];
}

const rejectsAndSaves: DialogCase<never>[] = [
  {
    type: AddBlockerModalComponent,
    submit: dialog => dialog.onSubmit(),
    fill: dialog => dialog.blocker.update(blocker => ({ ...blocker, title: 'No VPN', description: 'Waiting', slaHoursLimit: 4 })),
    rejects: [
      [dialog => dialog.fields.title().value.set(' '), 'title is mandatory'],
      [dialog => dialog.fields.title().value.set('ab'), 'at least 3'],
      [dialog => dialog.fields.title().value.set(long(250)), 'exceed 250'],
      [dialog => dialog.fields.description().value.set(' '), 'context is mandatory'],
      [dialog => dialog.fields.description().value.set(long(2000)), 'exceed 2000'],
      [dialog => dialog.fields.slaHoursLimit().value.set(0), 'between 1 and 168'],
      [dialog => dialog.fields.slaHoursLimit().value.set(200), 'between 1 and 168'],
      [dialog => dialog.fields.slaHoursLimit().value.set(NaN), 'between 1 and 168']
    ]
  } satisfies DialogCase<AddBlockerModalComponent>,
  {
    type: ResolveBlockerModalComponent,
    inputs: { blocker: { id: 'b1', title: 'VPN', category: 'EnvironmentAccess', hoursWaiting: 2.26 } },
    submit: dialog => dialog.onConfirm(),
    fill: dialog => dialog.setPreset('Fixed'),
    rejects: [
      [dialog => dialog.fields.notes().value.set(' '), 'notes are mandatory'],
      [dialog => dialog.fields.notes().value.set(long(2000)), 'exceed 2000'],
      [dialog => dialog.fields.blockedHours().value.set(-1), 'between 0 and 1000'],
      [dialog => dialog.fields.blockedHours().value.set(1001), 'between 0 and 1000'],
      [dialog => dialog.fields.blockedHours().value.set(NaN), 'between 0 and 1000']
    ]
  } satisfies DialogCase<ResolveBlockerModalComponent>,
  {
    type: BookLeaveModalComponent,
    inputs: { members: MEMBERS },
    submit: dialog => dialog.onConfirmSubmit(),
    fill: dialog => dialog.setReason('Holiday'),
    rejects: [
      [dialog => dialog.fields.teamMemberId().value.set(''), 'select a team member'],
      [dialog => dialog.fields.startDate().value.set(''), 'Start date is mandatory'],
      [dialog => dialog.fields.endDate().value.set(''), 'End date is mandatory'],
      [dialog => dialog.fields.endDate().value.set('2000-01-01'), 'earlier than start'],
      [dialog => dialog.fields.reason().value.set(' '), 'Reason is mandatory'],
      [dialog => dialog.fields.reason().value.set(long(500)), 'exceed 500']
    ]
  } satisfies DialogCase<BookLeaveModalComponent>,
  {
    type: GiveKudosModalComponent,
    inputs: { members: MEMBERS },
    submit: dialog => dialog.onSubmit(),
    fill: dialog => dialog.setPreset('Thank you'),
    rejects: [
      [dialog => dialog.fields.senderId().value.set(''), 'who is giving'],
      [dialog => dialog.fields.receiverId().value.set(''), 'teammate to appreciate'],
      [dialog => dialog.fields.receiverId().value.set('m1'), 'same teammate'],
      [dialog => dialog.fields.message().value.set(' '), 'message is mandatory'],
      [dialog => dialog.fields.message().value.set('x'), 'at least 2'],
      [dialog => dialog.fields.message().value.set(long(1000)), 'exceed 1000']
    ]
  } satisfies DialogCase<GiveKudosModalComponent>,
  {
    type: AddRetroCardModalComponent,
    inputs: { members: MEMBERS },
    submit: dialog => dialog.onSubmit(),
    fill: dialog => dialog.applyPreset('Good reviews'),
    rejects: [
      [dialog => dialog.fields.content().value.set(' '), 'content is mandatory'],
      [dialog => dialog.fields.content().value.set(long(1000)), 'exceed 1000']
    ]
  } satisfies DialogCase<AddRetroCardModalComponent>,
  {
    type: RecordFeedbackModalComponent,
    inputs: { members: MEMBERS },
    submit: dialog => dialog.onSubmit(),
    fill: dialog => {
      dialog.setSmFeedback('Great');
      dialog.setCdlFeedback('Steady');
      dialog.setClientFeedback('Happy');
      dialog.setSelfReflection('Learned');
    },
    rejects: [
      [dialog => dialog.fields.teamMemberId().value.set(''), 'select a team member'],
      [dialog => dialog.fields.monthYear().value.set(''), 'Month/Year'],
      [dialog => dialog.setSmFeedback(' '), 'feedback is mandatory'],
      [dialog => dialog.setSmFeedback(long(4000)), 'Scrum Master feedback cannot exceed'],
      [dialog => dialog.setCdlFeedback(long(4000)), 'CDL feedback cannot exceed'],
      [dialog => dialog.setClientFeedback(long(4000)), 'Client feedback cannot exceed'],
      [dialog => dialog.setSelfReflection(long(4000)), 'Self reflection cannot exceed'],
      [dialog => dialog.fields.smRating().value.set(0), 'between 1 and 5'],
      [dialog => dialog.fields.smRating().value.set(6), 'between 1 and 5'],
      [dialog => dialog.fields.smRating().value.set(NaN), 'between 1 and 5']
    ]
  } satisfies DialogCase<RecordFeedbackModalComponent>,
  {
    type: LogStandupModalComponent,
    inputs: { members: MEMBERS },
    submit: dialog => dialog.onSubmit(),
    fill: dialog => {
      dialog.appendYesterday('Login');
      dialog.appendToday('Tests');
      dialog.setBlocker('None');
    },
    rejects: [
      [dialog => dialog.fields.teamMemberId().value.set(''), 'select a team member'],
      [dialog => dialog.fields.yesterdaySummary().value.set(' '), "Yesterday's accomplishments is mandatory"],
      [dialog => dialog.fields.yesterdaySummary().value.set(long(1000)), 'exceed 1000'],
      [dialog => dialog.fields.todayPlan().value.set(' '), "Today's commitment is mandatory"],
      [dialog => dialog.fields.todayPlan().value.set(long(1000)), 'exceed 1000'],
      [dialog => dialog.setBlocker(long(1000)), 'exceed 1000'],
      [dialog => dialog.fields.moodScore().value.set(0), 'between 1 and 5'],
      [dialog => dialog.fields.moodScore().value.set(6), 'between 1 and 5'],
      [dialog => dialog.fields.moodScore().value.set(NaN), 'between 1 and 5']
    ]
  } satisfies DialogCase<LogStandupModalComponent>,
  {
    type: TechDebtModalComponent,
    submit: dialog => dialog.onSubmit(),
    fill: dialog => dialog.fields.title().value.set('Old library'),
    rejects: [
      [dialog => dialog.fields.title().value.set(' '), 'title is mandatory'],
      [dialog => dialog.fields.title().value.set('ab'), 'at least 3'],
      [dialog => dialog.fields.title().value.set(long(250)), 'exceed 250'],
      [dialog => dialog.fields.description().value.set(long(2000)), 'exceed 2000'],
      [dialog => dialog.fields.estimatedHours().value.set(0), 'between 1 and 1000'],
      [dialog => dialog.fields.estimatedHours().value.set(1001), 'between 1 and 1000'],
      [dialog => dialog.fields.estimatedHours().value.set(NaN), 'between 1 and 1000']
    ]
  } satisfies DialogCase<TechDebtModalComponent>,
  {
    type: TechTalkModalComponent,
    submit: dialog => dialog.onSubmit(),
    fill: dialog => dialog.talk.update(talk => ({ ...talk, topic: 'Signals', presenterId: 'm1' })),
    rejects: [
      [dialog => dialog.fields.topic().value.set(' '), 'topic is mandatory'],
      [dialog => dialog.fields.topic().value.set('ab'), 'at least 3'],
      [dialog => dialog.fields.topic().value.set(long(250)), 'exceed 250'],
      [dialog => dialog.fields.presenterId().value.set(''), 'select a presenter'],
      [dialog => dialog.fields.talkDate().value.set(''), 'date is mandatory'],
      [dialog => dialog.fields.durationMinutes().value.set('4'), 'between 5 and 480'],
      [dialog => dialog.fields.durationMinutes().value.set('481'), 'between 5 and 480'],
      [dialog => dialog.fields.durationMinutes().value.set('NaN'), 'between 5 and 480'],
      [dialog => dialog.fields.slidesUrl().value.set(long(500)), 'exceed 500'],
      [dialog => dialog.fields.keyTakeaways().value.set(long(2000)), 'exceed 2000']
    ]
  } satisfies DialogCase<TechTalkModalComponent>,
  {
    type: AddWorkItemModalComponent,
    submit: dialog => dialog.onSubmit(),
    fill: dialog => dialog.item.update(item => ({ ...item, title: 'Login page', acceptanceCriteria: 'It works' })),
    rejects: [
      [dialog => dialog.fields.title().value.set(' '), 'title is mandatory'],
      [dialog => dialog.fields.title().value.set('ab'), 'at least 3'],
      [dialog => dialog.fields.title().value.set(long(250)), 'exceed 250'],
      [dialog => dialog.fields.acceptanceCriteria().value.set(' '), 'Acceptance criteria is mandatory'],
      [dialog => dialog.fields.description().value.set(long(4000)), 'exceed 4000'],
      [dialog => dialog.fields.storyPoints().value.set(-1), 'between 0 and 100'],
      [dialog => dialog.fields.storyPoints().value.set(101), 'between 0 and 100'],
      [dialog => dialog.fields.estimatedHours().value.set(-1), 'between 0 and 1000'],
      [dialog => dialog.fields.estimatedHours().value.set(1001), 'between 0 and 1000'],
      [dialog => dialog.fields.estimatedHours().value.set(NaN), 'between 0 and 1000']
    ]
  } satisfies DialogCase<AddWorkItemModalComponent>,
  {
    type: EditSprintModalComponent,
    submit: dialog => dialog.onSubmit(),
    fill: dialog => dialog.fields.name().value.set('Sprint 1'),
    rejects: [
      [dialog => dialog.fields.name().value.set(' '), 'name is mandatory'],
      [dialog => dialog.fields.name().value.set('ab'), 'at least 3'],
      [dialog => dialog.fields.name().value.set(long(100)), 'exceed 100'],
      [dialog => dialog.fields.startDate().value.set(''), 'Start date is mandatory'],
      [dialog => dialog.fields.endDate().value.set(''), 'End date is mandatory'],
      [dialog => dialog.fields.endDate().value.set('2000-01-01'), 'earlier than start'],
      [dialog => dialog.fields.goal().value.set(long(500)), 'exceed 500'],
      [dialog => dialog.fields.dailyWorkingHours().value.set(0), 'between 1 and 24'],
      [dialog => dialog.fields.dailyWorkingHours().value.set(25), 'between 1 and 24'],
      [dialog => dialog.fields.dailyWorkingHours().value.set(NaN), 'between 1 and 24'],
      [dialog => dialog.fields.committedStoryPoints().value.set(-1), 'between 0 and 500'],
      [dialog => dialog.fields.committedStoryPoints().value.set(501), 'between 0 and 500']
    ]
  } satisfies DialogCase<EditSprintModalComponent>
] as unknown as DialogCase<never>[];

describe('Form dialogs', () => {
  let squad: SquadHarness;

  beforeEach(() => (squad = new SquadHarness()));

  for (const { type, inputs, submit, fill, rejects } of rejectsAndSaves) {
    describe((type as Type<unknown>).name, () => {
      it('explains what is wrong and does not save', () => {
        for (const [change, message] of rejects) {
          const component = squad.render(type as Type<unknown>, inputs).component as never;
          const saved = jasmine.createSpy('saved');
          const dialog = component as FormDialog;
          (dialog.save ?? dialog.resolve)!.subscribe(saved);

          fill(component);
          change(component);
          submit(component);

          expect(dialog.validationError()).toContain(message);
          expect(saved).not.toHaveBeenCalled();
        }
      });

      it('saves once, however often the button is pressed', () => {
        const component = squad.render(type as Type<unknown>, inputs).component as never;
        const saves = TestBed.inject(DialogSaves);
        (saves.closeWhenSaved as jasmine.Spy).and.callThrough();
        const saved = jasmine.createSpy('saved', () => saves.closeWhenSaved(BlockerActions.createBlockerSuccess, () => {}, () => {})).and.callThrough();
        const dialog = component as FormDialog;
        (dialog.save ?? dialog.resolve)!.subscribe(saved);

        fill(component);
        submit(component);
        submit(component);

        expect(dialog.validationError()).toBeNull();
        expect(saved).toHaveBeenCalledTimes(1);
      });
    });
  }
});
