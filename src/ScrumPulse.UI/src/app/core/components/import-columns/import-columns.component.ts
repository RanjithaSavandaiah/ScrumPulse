import { Component, computed, inject, input, output } from '@angular/core';
import { DemoModeService } from '../../../demo/demo-mode.service';
import { ScrumStateService } from '../../services/scrum-state.service';
import { downloadFile } from '../../utils/download-file';
import { exampleImport } from '../../utils/example-import';
import { ImportKind, columnsOf } from '../../utils/mask-import';
import { IconComponent } from '../icon/icon.component';

/** Which columns an import reads and what each of them is for, from the same list the import uses. */
@Component({
  selector: 'app-import-columns',
  imports: [IconComponent],
  template: `
    <details class="columns" open data-testid="import-columns">
      <summary>Columns to include</summary>
      <table>
        <tbody>
          @for (column of columns(); track column.name) {
            <tr>
              <th scope="row">
                {{ column.name }}
                @if (column.isRequired) { <span class="required">Required</span> }
              </th>
              <td>{{ column.use }}</td>
            </tr>
          }
        </tbody>
      </table>
      <p>Everything except the required one is optional, but a figure that needs it stays empty. Other columns can be in the file. They are not sent.</p>
      <div class="actions">
        <button type="button" class="btn-secondary" (click)="download()">
          <app-icon name="download" [size]="14" /> Download an example
        </button>
        @if (isDemo()) {
          <button type="button" class="btn-secondary" (click)="chosen.emit(example())">Use the example</button>
        }
      </div>
    </details>
  `,
  styleUrl: './import-columns.component.css'
})
export class ImportColumnsComponent {
  private readonly state = inject(ScrumStateService);

  readonly kind = input.required<ImportKind>();

  /** The example, in the demo, where nobody has a file at hand. */
  readonly chosen = output<File>();

  protected readonly isDemo = inject(DemoModeService).isActive;
  protected readonly columns = computed(() => columnsOf(this.kind()));

  protected example(): File {
    return exampleImport(this.kind(), this.state.squadMembers(), this.state.sprints());
  }

  protected download(): void {
    const file = this.example();
    downloadFile(file.name, file);
  }
}
