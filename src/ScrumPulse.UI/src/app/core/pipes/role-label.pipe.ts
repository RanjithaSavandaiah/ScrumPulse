import { Pipe, PipeTransform } from '@angular/core';
import { getRoleLabel } from '../utils/format-utils';

@Pipe({
  name: 'roleLabel'
})
export class RoleLabelPipe implements PipeTransform {
  transform(role?: string | null): string {
    return getRoleLabel(role);
  }
}
