import { Component, input, output, signal } from '@angular/core';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { ImportColumnsComponent } from '../../../../core/components/import-columns/import-columns.component';
import { MaskedUploadComponent } from '../../../../core/components/masked-upload/masked-upload.component';

@Component({
  selector: 'app-import-pull-requests-modal',
  imports: [IconComponent, ImportColumnsComponent, MaskedUploadComponent],
  templateUrl: './import-pull-requests-modal.component.html',
  styleUrl: './import-pull-requests-modal.component.css'
})
export class ImportPullRequestsModalComponent {
  readonly isImporting = input(false);
  readonly close = output<void>();
  readonly upload = output<File>();

  readonly selectedFile = signal<File | null>(null);

  onFileSelected(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (file) this.selectedFile.set(file);
  }
}
