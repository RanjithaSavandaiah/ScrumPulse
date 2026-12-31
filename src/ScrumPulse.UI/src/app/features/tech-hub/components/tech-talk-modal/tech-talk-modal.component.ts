import { Component, OnInit, inject, signal, input, output } from '@angular/core';

import { FormField, FormRoot, form, required, validate } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { firstError, text, webLink } from '../../../../core/forms/rules';
import { TechTalkRequest } from '../../../../core/models/requests';
import { TechTalkLog } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';

import { CORE_PIPES } from '../../../../core/pipes';

@Component({
  selector: 'app-tech-talk-modal',
  imports: [FormField, FormRoot, IconComponent, ...CORE_PIPES],
  templateUrl: './tech-talk-modal.component.html',
  styleUrl: './tech-talk-modal.component.css'
})
export class TechTalkModalComponent implements OnInit {
  readonly techTalk = input<TechTalkLog | null>(null);
  readonly close = output<void>();
  readonly save = output<TechTalkRequest>();
  readonly delete = output<string>();

  state = inject(ScrumStateService);
  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly talk = signal({
    topic: '',
    presenterId: '',
    talkDate: new Date().toISOString().split('T')[0],
    // Selects return text.
    durationMinutes: '30',
    keyTakeaways: '',
    slidesUrl: ''
  });

  readonly fields = form(this.talk, path => {
    text(path.topic, 'Tech talk topic', { min: 3, max: 250, mandatory: true });
    required(path.presenterId, { message: 'Please select a presenter' });
    required(path.talkDate, { message: 'Talk date is mandatory' });
    validate(path.durationMinutes, ({ value }) =>
      Number(value()) >= 5 && Number(value()) <= 480
        ? undefined
        : { kind: 'range', message: 'Duration must be between 5 and 480 minutes' }
    );
    text(path.slidesUrl, 'Slides URL', { max: 500 });
    webLink(path.slidesUrl, 'Slides URL');
    text(path.keyTakeaways, 'Key takeaways', { max: 2000 });
  });

  durations = [
    { value: 15, label: '15 Minutes (Lightning Talk)' },
    { value: 30, label: '30 Minutes (Standard Sharing)' },
    { value: 45, label: '45 Minutes (Deep Dive)' },
    { value: 60, label: '60 Minutes (Workshop / Demo)' }
  ];

  ngOnInit(): void {
    const techTalk = this.techTalk();
    if (techTalk) {
      this.talk.set({
        topic: techTalk.topic || '',
        presenterId: techTalk.presenterId || '',
        talkDate: new Date(techTalk.talkDate || Date.now()).toISOString().split('T')[0],
        durationMinutes: String(techTalk.durationMinutes || 30),
        keyTakeaways: techTalk.keyTakeaways || '',
        slidesUrl: techTalk.slidesUrl || ''
      });
    } else {
      this.fields.presenterId().value.set(this.state.currentMember()?.id ?? '');
    }
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    const talk = this.talk();
    this.save.emit({
      topic: talk.topic.trim(),
      presenterId: talk.presenterId,
      talkDate: new Date(talk.talkDate).toISOString(),
      durationMinutes: Number(talk.durationMinutes),
      keyTakeaways: talk.keyTakeaways.trim(),
      slidesUrl: talk.slidesUrl.trim() || null
    });
  }

  onDelete(): void {
    const techTalk = this.techTalk();
    if (techTalk?.id) {
      this.delete.emit(techTalk.id);
    }
  }
}
