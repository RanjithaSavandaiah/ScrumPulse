import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { Blocker, WorkItem } from '../../../../core/models/scrum.models';
import { CORE_PIPES } from '../../../../core/pipes';
import { STATES, TYPES, duration } from '../../squad-work';

@Component({
  selector: 'app-work-item-details',
  imports: [RouterLink, IconComponent, ...CORE_PIPES],
  templateUrl: './work-item-details.component.html',
  styleUrl: './work-item-details.component.css'
})
export class WorkItemDetailsComponent {
  readonly item = input.required<WorkItem>();
  readonly blockers = input.required<Blocker[]>();
  readonly closed = output<void>();

  readonly types = TYPES;
  readonly states = STATES;
  readonly duration = duration;
}
