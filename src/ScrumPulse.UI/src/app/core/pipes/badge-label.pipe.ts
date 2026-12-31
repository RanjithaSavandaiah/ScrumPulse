import { Pipe, PipeTransform } from '@angular/core';
import { getBadgeLabel } from '../utils/format-utils';

@Pipe({
  name: 'badgeLabel'
})
export class BadgeLabelPipe implements PipeTransform {
  transform(badge?: string | null): string {
    return getBadgeLabel(badge);
  }
}
