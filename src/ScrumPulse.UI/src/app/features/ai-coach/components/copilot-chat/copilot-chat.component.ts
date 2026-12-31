import { Component, inject, input, output, signal } from '@angular/core';

import { DemoModeService } from '../../../../demo/demo-mode.service';
import { FormField, form } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';

@Component({
  selector: 'app-copilot-chat',
  imports: [FormField, IconComponent],
  templateUrl: './copilot-chat.component.html',
  styleUrl: './copilot-chat.component.css'
})
export class CopilotChatComponent {
  readonly messages = input<{
    isUser: boolean;
    text: string;
}[]>([]);
  readonly sendMessage = output<string>();

  protected readonly isDemo = inject(DemoModeService).isActive;

  readonly inputText = signal('');
  readonly inputField = form(this.inputText);

  onSend() {
    if (!this.inputText().trim()) return;
    this.sendMessage.emit(this.inputText());
    this.inputText.set('');
  }
}
