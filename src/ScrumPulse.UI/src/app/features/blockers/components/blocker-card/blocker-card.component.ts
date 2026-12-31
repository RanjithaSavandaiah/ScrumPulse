import { Component, input, output } from '@angular/core';

import { IconComponent } from '../../../../core/components/icon/icon.component';
import { Blocker } from '../../../../core/models/scrum.models';

@Component({
  selector: 'app-blocker-card',
  imports: [IconComponent],
  templateUrl: './blocker-card.component.html',
  styleUrl: './blocker-card.component.css'
})
export class BlockerCardComponent {
  readonly blocker = input.required<Blocker>();
  readonly resolve = output<Blocker>();
  readonly edit = output<Blocker>();
  readonly delete = output<Blocker>();
}
