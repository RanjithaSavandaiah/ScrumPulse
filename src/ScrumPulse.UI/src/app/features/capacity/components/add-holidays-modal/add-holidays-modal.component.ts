import { Component, computed, input, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormField, form } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { HolidaysRequest } from '../../../../core/models/requests';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { readHolidayList } from '../../../../core/utils/holiday-list';

const MOST_DAYS = 100;

@Component({
  selector: 'app-add-holidays-modal',
  imports: [DatePipe, FormField, IconComponent],
  templateUrl: './add-holidays-modal.component.html',
  styleUrl: './add-holidays-modal.component.css'
})
export class AddHolidaysModalComponent {
  readonly locations = input.required<string[]>();
  readonly close = output<void>();
  readonly save = output<HolidaysRequest>();

  readonly isSaving = injectSaving();
  /** Empty for everybody. */
  readonly entry = signal({ location: '', list: '' });
  readonly fields = form(this.entry);

  readonly lines = computed(() => readHolidayList(this.entry().list));
  readonly problem = computed(() => {
    const unclear = this.lines().filter(line => line.problem).length;
    if (unclear > 0) return unclear === 1 ? 'Correct the marked line before saving.' : `Correct the ${unclear} marked lines before saving.`;
    return this.lines().length > MOST_DAYS ? `Add at most ${MOST_DAYS} days at a time.` : '';
  });
  readonly canSave = computed(() => this.lines().length > 0 && !this.problem() && !this.isSaving());

  onSave(): void {
    if (!this.canSave()) return;
    // The same day twice in the list is one holiday, and the last name counts.
    const names = new Map(this.lines().map(({ date, name }) => [date, name]));
    this.save.emit({ location: this.entry().location, days: [...names].map(([date, name]) => ({ date, name })) });
  }
}
