import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormField, FormRoot, SchemaPath, form, maxLength, minLength, validate } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { FieldErrorComponent } from '../../core/components/field-error/field-error.component';
import { IconComponent } from '../../core/components/icon/icon.component';
import { ImportColumnsComponent } from '../../core/components/import-columns/import-columns.component';
import { MaskedUploadComponent } from '../../core/components/masked-upload/masked-upload.component';
import { mandatory } from '../../core/forms/rules';
import { ApiError } from '../../core/interceptors/error.interceptor';
import {
  BoardAssigneeFilter,
  BoardConnection,
  BoardConnectionService,
  BoardStateMapping,
  BoardSyncResult,
  ContentSensitivityPolicy,
  SaveBoardConnectionRequest,
  WorkItemStatus
} from '../../core/services/board-connection.service';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { FIELD_STATUS_CLASSES } from '../../core/forms/field-status';
import { JoinSquadComponent } from '../navbar/components/join-squad/join-squad.component';

interface StateMappingRow {
  boardState: string;
  status: WorkItemStatus;
}

type PendingAction = 'save' | 'test' | 'sync' | 'resync' | 'import' | 'delete' | null;

const NEW_CONNECTION = {
  organizationUrl: '',
  projectName: '',
  teamOrAreaPath: '',
  personalAccessToken: '',
  assigneeFilter: 'RosterMembersOnly' as BoardAssigneeFilter,
  contentPolicy: 'MetricsOnly' as ContentSensitivityPolicy,
  isEnabled: true
};

/** Same limits as the server. */
function limitLength(path: SchemaPath<string>, label: string, limit: number): void {
  maxLength(path, limit, { message: `${label} must be ${limit} characters or fewer.` });
}

/** The server checks this too, and also the host. */
function httpsUrl(path: SchemaPath<string>): void {
  validate(path, ({ value }) => {
    const url = value().trim();

    if (!url) return undefined;
    if (!URL.canParse(url)) {
      return { kind: 'url', message: 'Enter a full URL, for example https://dev.azure.com/contoso.' };
    }
    return new URL(url).protocol === 'https:'
      ? undefined
      : { kind: 'https', message: 'The URL must start with https:// so the token is never sent in clear text.' };
  });
}

/**
 * Azure DevOps connection, file import and state mapping. The token cannot be shown, so an empty field keeps
 * the stored one.
 */
@Component({
  selector: 'app-board-connection',
  providers: [FIELD_STATUS_CLASSES],
  imports: [
    DatePipe,
    FormField,
    FormRoot,
    RouterLink,
    IconComponent,
    FieldErrorComponent,
    ImportColumnsComponent,
    JoinSquadComponent,
    MaskedUploadComponent
  ],
  templateUrl: './board-connection.component.html',
  styleUrls: ['./board-connection.component.css', './board-connection.form.css']
})
export class BoardConnectionComponent {
  private readonly boardConnections = inject(BoardConnectionService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly state = inject(ScrumStateService);

  protected readonly settings = signal(NEW_CONNECTION);

  protected readonly fields = form(this.settings, path => {
    mandatory(path.organizationUrl, 'Organisation URL is required.');
    limitLength(path.organizationUrl, 'Organisation URL', 300);
    httpsUrl(path.organizationUrl);
    mandatory(path.projectName, 'Project name is required.');
    limitLength(path.projectName, 'Project name', 200);
    limitLength(path.teamOrAreaPath, 'Area path', 400);
    minLength(path.personalAccessToken, 8, { message: 'Personal access token must be at least 8 characters.' });
    limitLength(path.personalAccessToken, 'Personal access token', 500);
  });

  protected readonly connection = signal<BoardConnection | null>(null);
  protected readonly stateMappingRows = signal<StateMappingRow[]>([]);
  protected readonly syncResult = signal<BoardSyncResult | null>(null);
  protected readonly testResult = signal<{ succeeded: boolean; message: string } | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly statusMessage = signal<string | null>(null);
  protected readonly pendingAction = signal<PendingAction>(null);
  protected readonly isLoading = signal(true);
  protected readonly isConfirmingDelete = signal(false);
  protected readonly chosenFile = signal<File | null>(null);

  protected readonly hasAttemptedSubmit = signal(false);

  protected readonly isConnected = computed(() => this.connection()?.hasStoredCredential === true);

  protected readonly isSyncingPaused = computed(() => this.connection()?.isEnabled === false);

  protected readonly assigneeFilters = [
    {
      value: 'RosterMembersOnly',
      label: 'Roster members only',
      hint: 'Imports only work assigned to someone on this squad.'
    },
    {
      value: 'EveryoneInAreaPath',
      label: 'Everyone in the area path',
      hint: 'Only safe where the area path already isolates this squad.'
    }
  ] as const;

  protected readonly contentPolicies = [
    {
      value: 'MetricsOnly',
      label: 'Metrics only (recommended)',
      hint: 'States, dates, points and assignee. No titles, no descriptions.'
    },
    {
      value: 'RedactedTitles',
      label: 'Redacted titles',
      hint: 'Titles with URLs and anything resembling a secret stripped out.'
    },
    {
      value: 'RedactedTitlesAndDescriptions',
      label: 'Redacted titles and descriptions',
      hint: 'Private deployments only. Descriptions are where pasted credentials turn up.'
    }
  ] as const;

  protected readonly workItemStatuses = [
    { value: 'Backlog', label: 'Backlog' },
    { value: 'InProgress', label: 'In progress' },
    { value: 'PrCreated', label: 'PR created' },
    { value: 'PrApproved', label: 'PR approved' },
    { value: 'Merged', label: 'Merged' },
    { value: 'InQa', label: 'In QA' },
    { value: 'Done', label: 'Done' }
  ] as const;

  protected readonly selectedAssigneeFilterHint = computed(
    () =>
      this.assigneeFilters.find((option) => option.value === this.settings().assigneeFilter)
        ?.hint ?? ''
  );

  protected readonly selectedContentPolicyHint = computed(
    () =>
      this.contentPolicies.find((option) => option.value === this.settings().contentPolicy)
        ?.hint ?? ''
  );

  constructor() {
    // This page can be opened on its own.
    if (this.state.isSignedIn() === null) this.state.checkSession();

    effect(() => {
      if (!this.state.isSignedIn()) return;
      untracked(() => {
        // Masking recognises people and sprints by these.
        this.state.loadRosterAndSprints();
        this.loadConnection();
      });
    });
  }

  protected save(): void {
    this.hasAttemptedSubmit.set(true);
    this.clearOutcomes();

    if (this.fields().invalid()) {
      this.fields().markAsTouched();
      this.errorMessage.set('Fix the highlighted fields, then save again.');
      return;
    }

    if (!this.isConnected() && !this.settings().personalAccessToken.trim()) {
      // A new connection needs a token.
      this.fields.personalAccessToken().markAsTouched();
      this.errorMessage.set(
        'A personal access token is needed the first time, so the sync has something to authenticate with.'
      );
      return;
    }

    this.pendingAction.set('save');

    this.boardConnections
      .saveConnection(this.buildSaveRequest())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (connection) => {
          this.applyConnection(connection);
          this.pendingAction.set(null);
          this.statusMessage.set('Connection saved.');
        },
        error: (error: ApiError) => this.reportFailure(error, 'The connection could not be saved.')
      });
  }

  protected testConnection(): void {
    this.clearOutcomes();
    this.pendingAction.set('test');

    this.boardConnections
      .testConnection()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.pendingAction.set(null);
          this.testResult.set({
            succeeded: result.succeeded,
            message:
              result.message ??
              (result.succeeded
                ? 'Azure DevOps accepted the stored token.'
                : 'Azure DevOps rejected the stored token.')
          });
        },
        error: (error: ApiError) => this.reportFailure(error, 'The connection could not be tested.')
      });
  }

  protected sync(fullResync: boolean): void {
    this.clearOutcomes();
    this.pendingAction.set(fullResync ? 'resync' : 'sync');

    this.boardConnections
      .sync(fullResync)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.pendingAction.set(null);
          this.syncResult.set(result);
          this.loadConnection();
        },
        error: (error: ApiError) => this.reportFailure(error, 'The sync did not complete.')
      });
  }

  protected chooseFile(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];

    if (!file) {
      return;
    }

    this.chosenFile.set(null);

    if (!file.name.toLowerCase().endsWith('.csv')) {
      this.clearOutcomes();
      this.errorMessage.set('Only a .csv export is supported.');
      input.value = '';
      return;
    }

    if (file.size === 0) {
      this.clearOutcomes();
      this.errorMessage.set('The selected CSV file is empty.');
      input.value = '';
      return;
    }

    if (file.size > 10 * 1024 * 1024) {
      this.clearOutcomes();
      this.errorMessage.set('CSV file size cannot exceed 10 MB.');
      input.value = '';
      return;
    }

    this.clearOutcomes();
    this.chosenFile.set(file);

    // Choosing the same file again must raise an event.
    input.value = '';
  }

  protected takeFile(file: File): void {
    this.clearOutcomes();
    this.chosenFile.set(file);
  }

  protected importFile(file: File): void {
    this.clearOutcomes();
    this.pendingAction.set('import');

    this.boardConnections
      .importFile(file)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.pendingAction.set(null);
          this.chosenFile.set(null);
          this.syncResult.set(result);
          this.loadConnection();
        },
        error: (error: ApiError) => this.reportFailure(error, 'The file could not be imported.')
      });
  }

  protected requestDelete(): void {
    this.clearOutcomes();
    this.isConfirmingDelete.set(true);
  }

  protected cancelDelete(): void {
    this.isConfirmingDelete.set(false);
  }

  protected confirmDelete(): void {
    this.isConfirmingDelete.set(false);
    this.pendingAction.set('delete');

    this.boardConnections
      .deleteConnection()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.pendingAction.set(null);
          this.connection.set(null);
          this.fields().reset(NEW_CONNECTION);
          this.hasAttemptedSubmit.set(false);
          this.loadStateMappingDefaults();
          this.statusMessage.set('Connection removed and the stored token destroyed.');
        },
        error: (error: ApiError) => this.reportFailure(error, 'The connection could not be removed.')
      });
  }

  protected onStateMapped(boardState: string, event: Event): void {
    const status = (event.target as HTMLSelectElement).value as WorkItemStatus;

    this.stateMappingRows.update((rows) =>
      rows.map((row) => (row.boardState === boardState ? { ...row, status } : row))
    );
  }

  protected get tokenPlaceholder(): string {
    return this.isConnected()
      ? 'Leave blank to keep the stored token'
      : 'Paste the personal access token';
  }

  private loadConnection(): void {
    this.boardConnections
      .getConnection()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (connection) => {
          this.isLoading.set(false);

          if (connection) {
            this.applyConnection(connection);
            return;
          }

          this.loadStateMappingDefaults();
        },
        error: (error: ApiError) => {
          this.isLoading.set(false);
          this.reportFailure(error, 'The board connection could not be loaded.');
        }
      });
  }

  private loadStateMappingDefaults(): void {
    this.boardConnections
      .getStateMappingDefaults()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (defaults) => this.setStateMappingRows(defaults.azureDevOpsDefaults),

        // The server uses the same defaults, so this is no reason for an error.
        error: () => this.stateMappingRows.set([])
      });
  }

  private applyConnection(connection: BoardConnection): void {
    const previous = this.connection();
    const hasStoredCredential = connection.hasStoredCredential || (previous?.hasStoredCredential ?? false);
    this.connection.set({ ...connection, hasStoredCredential });

    this.settings.set({
      organizationUrl: connection.organizationUrl,
      projectName: connection.projectName,
      teamOrAreaPath: connection.teamOrAreaPath ?? '',
      assigneeFilter: connection.assigneeFilter,
      contentPolicy: connection.contentPolicy,
      isEnabled: connection.isEnabled,
      // Always empty. Dots could be saved by accident.
      personalAccessToken: ''
    });
    this.fields.personalAccessToken().reset();

    const mapping = connection.stateMapping ?? {};

    if (Object.keys(mapping).length > 0) {
      this.setStateMappingRows(mapping);
      return;
    }

    this.loadStateMappingDefaults();
  }

  private setStateMappingRows(mapping: BoardStateMapping): void {
    this.stateMappingRows.set(
      Object.entries(mapping).map(([boardState, status]) => ({ boardState, status }))
    );
  }

  private buildSaveRequest(): SaveBoardConnectionRequest {
    const value = this.settings();
    const token = value.personalAccessToken.trim();
    const areaPath = value.teamOrAreaPath.trim();

    const request: SaveBoardConnectionRequest = {
      organizationUrl: value.organizationUrl.trim(),
      projectName: value.projectName.trim(),
      teamOrAreaPath: areaPath.length > 0 ? areaPath : null,
      assigneeFilter: value.assigneeFilter,
      contentPolicy: value.contentPolicy,
      isEnabled: value.isEnabled,
      stateMapping: this.buildStateMapping()
    };

    // Leaving it out keeps the stored token.
    return token.length > 0 ? { ...request, personalAccessToken: token } : request;
  }

  private buildStateMapping(): BoardStateMapping {
    return this.stateMappingRows().reduce<BoardStateMapping>((mapping, row) => {
      mapping[row.boardState] = row.status;
      return mapping;
    }, {});
  }

  private clearOutcomes(): void {
    this.errorMessage.set(null);
    this.statusMessage.set(null);
    this.testResult.set(null);
    this.syncResult.set(null);
  }

  private reportFailure(error: ApiError, fallback: string): void {
    this.pendingAction.set(null);

    if (error.status === 403) {
      this.errorMessage.set(
        'Scrum Master role required. Switch your role to Scrum Master in the top navigation and enter your PIN to manage Azure DevOps board connection and data sync.'
      );
      return;
    }

    this.errorMessage.set(error.error ? error.message : fallback);
  }
}
