import { Component, OnInit, inject, input, output, signal } from '@angular/core';

import { FormField, form, max, min } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { DEFAULT_DAILY_WORKING_HOURS } from '../../../../core/constants/scrum.constants';

export interface FibonacciGuideItem {
  points: number;
  label: string;
  hourRange: string;
  minHours: number;
  maxHours: number;
  complexity: 'Trivial' | 'Low' | 'Moderate' | 'High' | 'Very High' | 'Epic / Decompose';
  riskLevel: 'Negligible' | 'Low' | 'Medium' | 'High' | 'Extreme';
  example: string;
  actionGuidance: string;
  badgeColor: string;
}

@Component({
  selector: 'app-estimation-matrix-modal',
  imports: [FormField, IconComponent],
  templateUrl: './estimation-matrix-modal.component.html',
  styleUrls: ['./estimation-matrix-modal.component.css', './estimation-matrix-modal.reference.css']
})
export class EstimationMatrixModalComponent implements OnInit {
  readonly initialHours = input<(number | null) | undefined>(null);
  readonly initialPoints = input<(number | null) | undefined>(null);

  readonly dailyWorkingHours = input<number | null>();

  readonly isSelectionMode = input<boolean>(false);
  readonly close = output<void>();
  readonly selectEstimation = output<{
    points: number;
    hours: number;
}>();

  state = inject(ScrumStateService);

  calculatorMode: 'hoursToPoints' | 'pointsToHours' = 'hoursToPoints';
  readonly inputHours = signal(8);
  readonly hoursField = form(this.inputHours, path => {
    min(path, 0.5);
    max(path, 100);
  });
  selectedPoint: number = 3;

  get benchmarkHours(): number {
    return this.dailyWorkingHours() || this.state.activeSprint()?.dailyWorkingHours || DEFAULT_DAILY_WORKING_HOURS;
  }

  get benchmarkHoursFormatted(): string {
    return Number(this.benchmarkHours).toFixed(1);
  }

  get conversionRatio(): number {
    return this.benchmarkHours;
  }

  ngOnInit(): void {
    const initialHours = this.initialHours();
    const initialPoints = this.initialPoints();
    if (initialHours !== undefined && initialHours !== null && initialHours > 0) {
      this.inputHours.set(initialHours);
      this.calculatorMode = 'hoursToPoints';
    } else if (initialPoints !== undefined && initialPoints !== null) {
      this.selectedPoint = initialPoints;
      this.calculatorMode = 'pointsToHours';
    }
  }

  readonly matrixItems: FibonacciGuideItem[] = [
    {
      points: 0,
      label: '0 SP',
      hourRange: '< 1 hour',
      minHours: 0,
      maxHours: 1,
      complexity: 'Trivial',
      riskLevel: 'Negligible',
      example: 'A typo or a setting.',
      actionGuidance: 'Just do it.',
      badgeColor: '#56647a'
    },
    {
      points: 1,
      label: '1 SP',
      hourRange: '1 – 4 hours',
      minHours: 1,
      maxHours: 4,
      complexity: 'Low',
      riskLevel: 'Low',
      example: 'A small bug with a known cause.',
      actionGuidance: 'Half a day.',
      badgeColor: 'var(--success-fill)'
    },
    {
      points: 2,
      label: '2 SP',
      hourRange: '4 – 8 hours',
      minHours: 4,
      maxHours: 8,
      complexity: 'Low',
      riskLevel: 'Low',
      example: 'A simple endpoint or component.',
      actionGuidance: '~1 developer day. Well-understood scope with minimal dependencies.',
      badgeColor: 'var(--secondary-fill)'
    },
    {
      points: 3,
      label: '3 SP',
      hourRange: '8 – 16 hours',
      minHours: 8,
      maxHours: 16,
      complexity: 'Moderate',
      riskLevel: 'Medium',
      example: 'A story with UI, API and tests.',
      actionGuidance: '~2 developer days. Standard feature baseline for sprint delivery.',
      badgeColor: 'var(--primary-fill)'
    },
    {
      points: 5,
      label: '5 SP',
      hourRange: '16 – 24 hours',
      minHours: 16,
      maxHours: 24,
      complexity: 'Moderate',
      riskLevel: 'Medium',
      example: 'An integration with another system.',
      actionGuidance: '~3 to 4 developer days. Involves some uncertainty; consider pairing.',
      badgeColor: 'var(--purple-fill)'
    },
    {
      points: 8,
      label: '8 SP',
      hourRange: '24 – 40 hours',
      minHours: 24,
      maxHours: 40,
      complexity: 'High',
      riskLevel: 'High',
      example: 'A large feature or a database migration.',
      actionGuidance: '~1 full sprint week. High complexity. Strongly recommend breaking into 3+5 or 5+3.',
      badgeColor: 'var(--warning-fill)'
    },
    {
      points: 13,
      label: '13+ SP',
      hourRange: '> 40 hours',
      minHours: 40,
      maxHours: 100,
      complexity: 'Epic / Decompose',
      riskLevel: 'Extreme',
      example: 'A new service, or work for several teams.',
      actionGuidance: 'Too large for a sprint. Split it.',
      badgeColor: 'var(--danger-fill)'
    }
  ];

  get calculatedPointFromHours(): FibonacciGuideItem {
    const hrs = Math.max(0, this.inputHours() || 0);
    if (hrs <= 1) return this.matrixItems[0];
    if (hrs <= 4) return this.matrixItems[1];
    if (hrs <= 8) return this.matrixItems[2];
    if (hrs <= 16) return this.matrixItems[3];
    if (hrs <= 24) return this.matrixItems[4];
    if (hrs <= 40) return this.matrixItems[5];
    return this.matrixItems[6];
  }

  get calculatedHoursFromPoint(): { min: number; max: number; average: number; item: FibonacciGuideItem } {
    const found = this.matrixItems.find(item => item.points === this.selectedPoint) || this.matrixItems[3];
    const avg = found.points === 0 ? 0.5 : (found.points >= 13 ? 48 : (found.minHours + found.maxHours) / 2);
    return {
      min: found.minHours,
      max: found.maxHours,
      average: avg,
      item: found
    };
  }

  applyToItem(): void {
    if (this.calculatorMode === 'hoursToPoints') {
      const match = this.calculatedPointFromHours;
      this.selectEstimation.emit({ points: match.points, hours: this.inputHours() });
    } else {
      const calc = this.calculatedHoursFromPoint;
      this.selectEstimation.emit({ points: this.selectedPoint, hours: calc.average });
    }
    this.close.emit();
  }
}
