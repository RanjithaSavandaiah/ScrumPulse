import { Component, input, output } from '@angular/core';

import { IconComponent, IconName } from '../icon/icon.component';

export interface ConfirmMemberPreview {
  name: string;
  role?: string;
  avatar?: string;
  badgeColor?: string;
}

@Component({
  selector: 'app-confirm-modal',
  imports: [IconComponent],
  templateUrl: './confirm-modal.component.html',
  styleUrl: './confirm-modal.component.css'
})
export class ConfirmModalComponent {
  readonly title = input<string>('Confirm Action');
  readonly message = input<string>('Are you sure you want to proceed?');
  readonly subMessage = input<string>();
  readonly confirmText = input<string>('Confirm');
  readonly cancelText = input<string>('Cancel');
  readonly confirmVariant = input<'danger' | 'warning' | 'primary'>('danger');
  readonly icon = input<IconName>('trash-2');
  readonly memberPreview = input<ConfirmMemberPreview>();

  readonly confirm = output<void>();
  readonly cancel = output<void>();

  onConfirm(): void {
    this.confirm.emit();
  }

  onCancel(): void {
    this.cancel.emit();
  }
}
