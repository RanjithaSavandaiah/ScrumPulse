import { Component, inject } from '@angular/core';

import { NotificationService, ActionNotification } from '../../services/notification.service';
import { IconComponent } from '../icon/icon.component';

@Component({
  selector: 'app-confirmation-popup',
  imports: [IconComponent],
  templateUrl: './confirmation-popup.component.html',
  styleUrl: './confirmation-popup.component.css'
})
export class ConfirmationPopupComponent {
  notificationService = inject(NotificationService);

  get notifications(): ActionNotification[] {
    return this.notificationService.notifications();
  }

  onDismiss(id: string): void {
    this.notificationService.dismiss(id);
  }

  getVariantColor(variant: string): string {
    switch (variant) {
      case 'success': return 'var(--success-text)';
      case 'danger': return 'var(--danger-text)';
      case 'warning': return 'var(--warning-text)';
      case 'info': return 'var(--secondary-text)';
      default: return 'var(--primary-text)';
    }
  }
}
