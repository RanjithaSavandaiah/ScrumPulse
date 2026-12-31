import { Component, computed, inject, input, linkedSignal, resource, signal } from '@angular/core';
import { ScrumStateService } from '../../services/scrum-state.service';
import { writeCsv } from '../../utils/csv';
import { ImportKind, maskImport } from '../../utils/mask-import';
import { readImportedPeople, rememberImportedPeople } from '../../utils/remembered-choices';
import { IconComponent } from '../icon/icon.component';

const PREVIEW_ROWS = 4;

/** Masks a chosen file in the browser and shows what is left of it. The screen around it sends `ready()`. */
@Component({
  selector: 'app-masked-upload',
  imports: [IconComponent],
  templateUrl: './masked-upload.component.html',
  styleUrl: './masked-upload.component.css'
})
export class MaskedUploadComponent {
  private readonly state = inject(ScrumStateService);

  readonly file = input.required<File | null>();
  readonly kind = input.required<ImportKind>();

  /** On again for every file, so nobody sends the next one as it is by accident. */
  protected readonly isMasked = linkedSignal({ source: this.file, computation: () => true });
  protected readonly members = this.state.squadMembers;

  private readonly chosenMembers = signal(readImportedPeople());
  protected readonly content = resource({ params: () => this.file() ?? undefined, loader: ({ params }) => params.text() });

  protected readonly result = computed(() =>
    this.content.hasValue()
      ? maskImport(this.content.value(), {
          kind: this.kind(),
          members: this.members(),
          sprints: this.state.sprints(),
          chosenMembers: this.chosenMembers()
        })
      : null
  );
  protected readonly header = computed(() => this.result()?.rows[0] ?? []);
  protected readonly preview = computed(() => this.result()?.rows.slice(1, PREVIEW_ROWS + 1) ?? []);
  protected readonly rowCount = computed(() => Math.max(0, (this.result()?.rows.length ?? 0) - 1));

  /** Null while there is nothing that may be sent. */
  readonly ready = computed<File | null>(() => {
    if (!this.isMasked()) return this.file();

    const result = this.result();
    if (!result || result.problem) return null;
    // The name of the original file can name a client too.
    return new File([writeCsv(result.rows)], `${this.kind()}.csv`, { type: 'text/csv' });
  });

  protected choose(person: string, event: Event): void {
    const { [person]: _, ...others } = this.chosenMembers();
    const memberId = (event.target as HTMLSelectElement).value;
    const chosen = memberId ? { ...others, [person]: memberId } : others;

    this.chosenMembers.set(chosen);
    rememberImportedPeople(chosen);
  }
}
