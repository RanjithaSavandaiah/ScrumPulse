import { Component, OnInit, input, output, signal } from '@angular/core';
import { FormField, form, min } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { mandatory } from '../../../../core/forms/rules';
import { PullRequestLogRequest } from '../../../../core/models/requests';
import { Sprint, TeamMember } from '../../../../core/models/scrum.models';
import { CORE_PIPES } from '../../../../core/pipes';
import { injectSaving } from '../../../../core/services/dialog-saves.service';

@Component({
  selector: 'app-log-pull-request-modal',
  imports: [FormField, IconComponent, ...CORE_PIPES],
  templateUrl: './log-pull-request-modal.component.html',
  styleUrl: './log-pull-request-modal.component.css'
})
export class LogPullRequestModalComponent implements OnInit {
  readonly members = input<TeamMember[]>([]);
  readonly sprints = input<Sprint[]>([]);
  readonly defaultSprintId = input('');
  readonly close = output<void>();
  readonly save = output<PullRequestLogRequest>();

  readonly isSubmitting = injectSaving();

  readonly pullRequest = signal({
    authorId: '',
    sprintId: '',
    prNumber: '',
    prTitle: '',
    totalCommentsCount: 0,
    actionableCommentsCount: 0,
    reviewSummary: '',
    reviewStatus: 'Approved'
  });

  readonly fields = form(this.pullRequest, path => {
    mandatory(path.authorId, 'Please select an author');
    mandatory(path.prNumber, 'Pull request number is mandatory');
    mandatory(path.prTitle, 'Pull request title is mandatory');
    min(path.totalCommentsCount, 0);
    min(path.actionableCommentsCount, 0);
  });

  ngOnInit(): void {
    this.fields.authorId().value.set(this.members()[0]?.id ?? '');
    this.fields.sprintId().value.set(this.defaultSprintId());
  }

  onSubmit(): void {
    if (this.fields().invalid() || this.isSubmitting()) return;

    const pullRequest = this.pullRequest();
    const total = pullRequest.totalCommentsCount || 0;
    this.save.emit({
      ...pullRequest,
      workItemId: null,
      reviewerId: null,
      prUrl: '',
      sprintId: pullRequest.sprintId || null,
      prNumber: pullRequest.prNumber.trim(),
      prTitle: pullRequest.prTitle.trim(),
      totalCommentsCount: total,
      actionableCommentsCount: Math.min(pullRequest.actionableCommentsCount || 0, total),
      reviewSummary: pullRequest.reviewSummary.trim()
    });
  }
}
