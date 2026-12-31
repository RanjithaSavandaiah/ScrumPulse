import { Component, inject, OnInit, signal } from '@angular/core';

import { RouterLink } from '@angular/router';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { InsightsService } from '../../core/services/insights.service';
import { IconComponent, IconName } from '../../core/components/icon/icon.component';
import { TeamPerformanceSummary } from '../../core/models/scrum.models';

export const DEFAULT_PERFORMANCE_SPRINT_COUNT = 6;
export const MIN_CHART_SCALE_BASELINE = 1;

@Component({
  selector: 'app-team-performance',
  imports: [RouterLink, IconComponent],
  templateUrl: './team-performance.component.html',
  styleUrls: ['./team-performance.component.css', './team-performance.metrics.css', './team-performance.highlights.css']
})
export class TeamPerformanceComponent implements OnInit {
  protected readonly Math = Math;
  state = inject(ScrumStateService);
  private readonly insights = inject(InsightsService);

  readonly summary = signal<TeamPerformanceSummary | null>(null);
  readonly loading = signal<boolean>(true);
  readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.loadPerformance();
  }

  loadPerformance(): void {
    this.loading.set(true);
    this.error.set(null);
    this.insights.getTeamPerformanceSummary().subscribe({
      next: (data) => {
        this.summary.set(data);
        this.loading.set(false);
      },
      error: (error) => {
        console.error('[TeamPerformanceComponent] Failed to load performance summary:', error);
        this.error.set(error.message);
        this.loading.set(false);
      }
    });
  }

  hasDataToAnalyze(): boolean {
    const summaryData = this.summary();
    return !!summaryData && summaryData.sprintsAnalyzed > 0 && summaryData.metrics.length > 0;
  }

  getGradeClass(grade: string): string {
    switch (grade) {
      case 'A+': return 'grade-aplus';
      case 'A': return 'grade-a';
      case 'B+': return 'grade-bplus';
      case 'B': return 'grade-b';
      case 'N/A':
      case '--': return 'grade-na';
      case 'D': return 'grade-d';
      default: return 'grade-c';
    }
  }

  getTrendIcon(direction: string): IconName {
    switch (direction) {
      case 'Up': return 'trending-up';
      case 'Down': return 'trending-down';
      default: return 'minus';
    }
  }

  getTrendClass(direction: string): string {
    switch (direction) {
      case 'Up': return 'trend-up';
      case 'Down': return 'trend-down';
      default: return 'trend-stable';
    }
  }

  getMetricCategoryClass(category: string): string {
    switch (category) {
      case 'Delivery': return 'cat-delivery';
      case 'Commitment': return 'cat-commitment';
      case 'Quality': return 'cat-quality';
      case 'Efficiency': return 'cat-efficiency';
      case 'Risk': return 'cat-risk';
      case 'Culture': return 'cat-culture';
      case 'Capacity': return 'cat-capacity';
      case 'Maturity': return 'cat-maturity';
      default: return '';
    }
  }

  getMaxDelivered(): number {
    const snapshots = this.summary()?.sprintSnapshots;
    if (!snapshots || snapshots.length === 0) return MIN_CHART_SCALE_BASELINE;
    return Math.max(...snapshots.map(snapshot => Math.max(snapshot.deliveredPoints, snapshot.committedPoints)), MIN_CHART_SCALE_BASELINE);
  }

  asIcon(name: string): IconName {
    return (name || 'activity') as IconName;
  }

  getHighlightSentimentClass(sentiment: string): string {
    return sentiment === 'Positive' ? 'sentiment-positive' : 'sentiment-neutral';
  }
}
