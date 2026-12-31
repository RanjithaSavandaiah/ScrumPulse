import { Component, input, output } from '@angular/core';

import { IconComponent } from '../../../../core/components/icon/icon.component';
import { TeamMember } from '../../../../core/models/scrum.models';

import { CORE_PIPES } from '../../../../core/pipes';

export const SECONDS_PER_MINUTE = 60;
export const SINGLE_DIGIT_SECOND_THRESHOLD = 10;
export const DEFAULT_STANDUP_TIMER_SECONDS = 120;

@Component({
  selector: 'app-standup-timer',
  imports: [IconComponent, ...CORE_PIPES],
  templateUrl: './standup-timer.component.html',
  styleUrl: './standup-timer.component.css'
})
export class StandupTimerComponent {
  readonly seconds = input<number>(DEFAULT_STANDUP_TIMER_SECONDS);
  readonly isRunning = input<boolean>(false);
  readonly currentSpeakerIndex = input<number>(0);
  readonly members = input<TeamMember[]>([]);
  readonly toggle = output<void>();
  readonly reset = output<void>();
  readonly nextSpeaker = output<void>();
  readonly selectSpeaker = output<number>();

  get currentSpeaker(): TeamMember | null {
    return this.members()[this.currentSpeakerIndex()] ?? this.members()[0] ?? null;
  }

  formatTimer(seconds: number): string {
    const minutes = Math.floor(seconds / SECONDS_PER_MINUTE);
    const remainingSeconds = seconds % SECONDS_PER_MINUTE;
    const paddedSeconds = remainingSeconds < SINGLE_DIGIT_SECOND_THRESHOLD ? `0${remainingSeconds}` : `${remainingSeconds}`;
    return `${minutes}:${paddedSeconds}`;
  }
}
