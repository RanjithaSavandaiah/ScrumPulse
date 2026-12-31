import { Component, input, output } from '@angular/core';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { AiSuggestionResponse } from '../../../../core/models/scrum.models';

@Component({
  selector: 'app-ai-analysis',
  imports: [IconComponent],
  templateUrl: './ai-analysis.component.html',
  styleUrl: './ai-analysis.component.css'
})
export class AiAnalysisComponent {
  readonly analysis = input.required<AiSuggestionResponse>();
  readonly isLoading = input(false);
  readonly refresh = output<void>();
}
