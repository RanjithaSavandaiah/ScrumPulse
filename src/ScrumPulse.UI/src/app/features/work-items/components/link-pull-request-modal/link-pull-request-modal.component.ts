import { Component, input, output, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { firstError, mandatory } from '../../../../core/forms/rules';
import { PullRequestLink, WorkItem } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';

/** The number in a GitHub, GitLab, Bitbucket or Azure DevOps link. */
const NUMBER_IN_LINK = /\/(?:pull|pulls|pull-requests|pullrequest|merge_requests)\/(\d+)/i;

const LINK_EXPLANATION = 'Paste the full link to the pull request, starting with https://';

@Component({
  selector: 'app-link-pull-request-modal',
  imports: [FormField, FormRoot, IconComponent],
  templateUrl: './link-pull-request-modal.component.html',
  styleUrl: './link-pull-request-modal.component.css'
})
export class LinkPullRequestModalComponent {
  readonly item = input.required<WorkItem>();
  readonly close = output<void>();
  readonly save = output<PullRequestLink>();

  protected readonly isSubmitting = injectSaving();
  protected readonly link = signal<PullRequestLink>({ prUrl: '', prNumber: '' });
  protected readonly fields = form(this.link, path => {
    required(path.prUrl, { message: LINK_EXPLANATION });
    pattern(path.prUrl, /^\s*https?:\/\/\S+\.\S+\s*$/i, { message: LINK_EXPLANATION });
    maxLength(path.prUrl, 500);
    mandatory(path.prNumber, 'Enter the pull request number');
    maxLength(path.prNumber, 50);
  });
  protected readonly error = signal<string | null>(null);

  protected onLinkChange(): void {
    const number = NUMBER_IN_LINK.exec(this.link().prUrl)?.[1];
    if (number) this.fields.prNumber().value.set(`#${number}`);
  }

  protected onSave(): void {
    const error = firstError(this.fields);
    this.error.set(error);
    if (error) return;

    const { prNumber, prUrl } = this.link();
    this.save.emit({ prNumber: prNumber.trim(), prUrl: prUrl.trim() });
  }
}
