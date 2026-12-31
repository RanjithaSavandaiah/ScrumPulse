import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideStore } from '@ngrx/store';
import { of, throwError } from 'rxjs';
import { PrMetricsComponent } from './pr-metrics.component';
import { PullRequestImportService } from '../../core/services/pull-request-import.service';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { appReducers } from '../../core/state';

describe('PrMetricsComponent', () => {
  let component: PrMetricsComponent;
  let fixture: ComponentFixture<PrMetricsComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PrMetricsComponent],
      providers: [
        ScrumStateService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideStore(appReducers)
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(PrMetricsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create the PR Metrics component', () => {
    expect(component).toBeTruthy();
  });

  it('should initialize with ALL sprints filter and closed modal', () => {
    expect(component.selectedSprintId()).toBe('ALL');
    expect(component.showLogPrModal()).toBeFalse();
  });

  it('should compute initial KPI aggregates cleanly', () => {
    expect(component.totalPrs()).toBe(0);
    expect(component.totalComments()).toBe(0);
    expect(component.totalActionableComments()).toBe(0);
    expect(component.overallActionabilityRate()).toBe(0);
  });

  it('should trigger state.syncPullRequests and display result on success', () => {
    const mockResult = {
      importedCount: 5,
      createdCount: 3,
      updatedCount: 2,
      syncedAtUtc: new Date().toISOString(),
      unmatchedAuthors: [],
      warnings: []
    };
    spyOn(TestBed.inject(PullRequestImportService), 'sync').and.returnValue(of(mockResult));

    component.onSyncAzureDevopsPrs();

    expect(TestBed.inject(PullRequestImportService).sync).toHaveBeenCalled();
    expect(component.isSyncingPrs()).toBeFalse();
    expect(component.syncResultBanner()).toEqual(mockResult);
    expect(component.syncErrorMessage()).toBeNull();
  });

  it('should handle error when syncPullRequests fails', () => {
    spyOn(TestBed.inject(PullRequestImportService), 'sync').and.returnValue(
      throwError(() => new Error('No board connected'))
    );

    component.onSyncAzureDevopsPrs();

    expect(component.isSyncingPrs()).toBeFalse();
    expect(component.syncResultBanner()).toBeNull();
    expect(component.syncErrorMessage()).toBe('No board connected');
  });
});
