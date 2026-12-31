import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { ConfirmModalComponent } from '../../../../core/components/confirm-modal/confirm-modal.component';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { PublicHoliday } from '../../../../core/models/scrum.models';
import { HolidaysRequest } from '../../../../core/models/requests';
import { DialogSaves } from '../../../../core/services/dialog-saves.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { LeaveActions } from '../../../../core/state';
import { toDay } from '../../../../core/utils/date-utils';
import { locationsOf } from '../../../../core/utils/holiday-calendar';
import { AddHolidaysModalComponent } from '../add-holidays-modal/add-holidays-modal.component';

@Component({
  selector: 'app-public-holidays',
  imports: [AddHolidaysModalComponent, ConfirmModalComponent, DatePipe, IconComponent, NgTemplateOutlet],
  templateUrl: './public-holidays.component.html',
  styleUrl: './public-holidays.component.css'
})
export class PublicHolidaysComponent {
  protected readonly state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);
  private readonly today = toDay(new Date());

  readonly isAdding = signal(false);
  readonly holidayToDelete = signal<PublicHoliday | null>(null);

  readonly upcoming = computed(() => this.state.holidays().filter(({ date }) => date >= this.today));
  readonly past = computed(() => this.state.holidays().filter(({ date }) => date < this.today).reverse());
  readonly locations = computed(() => locationsOf(this.state.squadMembers()));

  /** A holiday for a location without people changes nothing, and that is easy to miss. */
  isForNobody({ location }: PublicHoliday): boolean {
    return !!location && !this.locations().some(known => known.toLowerCase() === location.toLowerCase());
  }

  onSave(request: HolidaysRequest): void {
    this.saves.closeWhenSaved(LeaveActions.addHolidaysSuccess, () => this.state.addHolidays(request), () => this.isAdding.set(false));
  }

  onConfirmDelete(holiday: PublicHoliday): void {
    this.state.deleteHoliday(holiday.id);
    this.holidayToDelete.set(null);
  }
}
