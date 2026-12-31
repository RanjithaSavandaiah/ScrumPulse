import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable, map } from 'rxjs';
import { WorkItemStatus } from '../models/scrum.models';

export type { WorkItemStatus };

// The API sends the names of enums.
export type BoardAssigneeFilter = 'RosterMembersOnly' | 'EveryoneInAreaPath';

export type ContentSensitivityPolicy =
  | 'MetricsOnly'
  | 'RedactedTitles'
  | 'RedactedTitlesAndDescriptions';

export type WorkItemOrigin = 'Manual' | 'AzureDevOps' | 'FileImport';

export type BoardStateMapping = Record<string, WorkItemStatus>;

/** The API never returns the token. */
export interface BoardConnection {
  id: string;
  provider: WorkItemOrigin;
  organizationUrl: string;
  projectName: string;
  teamOrAreaPath: string | null;
  hasStoredCredential: boolean;
  assigneeFilter: BoardAssigneeFilter;
  contentPolicy: ContentSensitivityPolicy;
  isEnabled: boolean;
  lastSyncedAtUtc: string | null;
  lastSyncStatus: string | null;
  lastSyncItemCount: number;
  stateMapping: BoardStateMapping;
}

/** Without `personalAccessToken` the stored one is kept. */
export interface SaveBoardConnectionRequest {
  organizationUrl: string;
  projectName: string;
  teamOrAreaPath?: string | null;
  personalAccessToken?: string;
  assigneeFilter: BoardAssigneeFilter;
  contentPolicy: ContentSensitivityPolicy;
  isEnabled: boolean;
  stateMapping?: BoardStateMapping;
}

export interface BoardSyncResult {
  importedCount: number;
  createdCount: number;
  unmappedStates: string[];
  unmatchedAssignees: string[];
  warnings: string[];
  syncedAtUtc: string;
}

export interface BoardConnectionTestResult {
  succeeded: boolean;
  message: string | null;
}

export interface BoardStateMappingDefaults {
  azureDevOpsDefaults: BoardStateMapping;
}

const StatusToCode: Record<string, number> = {
  Backlog: 0,
  InProgress: 1,
  PrCreated: 2,
  PrApproved: 3,
  Merged: 4,
  InQa: 5,
  Done: 6
};

const CodeToStatus: Record<number, WorkItemStatus> = {
  0: 'Backlog',
  1: 'InProgress',
  2: 'PrCreated',
  3: 'PrApproved',
  4: 'Merged',
  5: 'InQa',
  6: 'Done'
};

@Service()
export class BoardConnectionService {
  private static readonly BaseUrl = '/api/board-connections';

  private readonly http = inject(HttpClient);

  /** 204 when there is no connection. */
  getConnection(): Observable<BoardConnection | null> {
    return this.http
      .get<BoardConnection>(BoardConnectionService.BaseUrl, { observe: 'response' })
      .pipe(map((response) => (response.status === 204 ? null : response.body)));
  }

  saveConnection(request: SaveBoardConnectionRequest): Observable<BoardConnection> {
    const payload = {
      ...request,
      stateMapping: request.stateMapping
        ? Object.fromEntries(
            Object.entries(request.stateMapping).map(([boardState, status]) => [
              boardState,
              typeof status === 'string' && status in StatusToCode ? StatusToCode[status] : status
            ])
          )
        : undefined
    };
    return this.http.put<BoardConnection>(BoardConnectionService.BaseUrl, payload);
  }

  deleteConnection(): Observable<void> {
    return this.http.delete<void>(BoardConnectionService.BaseUrl);
  }

  testConnection(): Observable<BoardConnectionTestResult> {
    return this.http.post<BoardConnectionTestResult>(`${BoardConnectionService.BaseUrl}/test`, {});
  }

  /** @param fullResync Reads everything again, for example after changing the state mapping. */
  sync(fullResync = false): Observable<BoardSyncResult> {
    return this.http.post<BoardSyncResult>(
      `${BoardConnectionService.BaseUrl}/sync`,
      {},
      { params: { fullResync } }
    );
  }

  /** The API expects the name "file". */
  importFile(file: File): Observable<BoardSyncResult> {
    const body = new FormData();
    body.append('file', file, file.name);

    return this.http.post<BoardSyncResult>(`${BoardConnectionService.BaseUrl}/import`, body);
  }

  getStateMappingDefaults(): Observable<BoardStateMappingDefaults> {
    return this.http
      .get<{ azureDevOpsDefaults: Record<string, number | WorkItemStatus> }>(
        `${BoardConnectionService.BaseUrl}/state-mapping-defaults`
      )
      .pipe(
        map((response) => ({
          azureDevOpsDefaults: Object.fromEntries(
            Object.entries(response.azureDevOpsDefaults || {}).map(([boardState, status]) => [
              boardState,
              typeof status === 'number' && status in CodeToStatus ? CodeToStatus[status] : status
            ])
          ) as BoardStateMapping
        }))
      );
  }
}
