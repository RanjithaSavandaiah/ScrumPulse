import { Component, input, output, signal } from '@angular/core';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { MaskedUploadComponent } from '../../../../core/components/masked-upload/masked-upload.component';
import { downloadFile } from '../../../../core/utils/download-file';

const SAMPLE_CSV = [
  '"PR Number","Title","Author","Reviewer","Sprint","Total Comments","Actionable Comments","Status","URL","Review Summary"',
  '"#101","Add Redis caching layer to repository","developer@company.com","lead@company.com","Sprint 1","12","4","Merged","https://dev.azure.com/org/proj/_git/repo/pullrequest/101","Themes: Performance, TestCoverage"',
  '"#102","Fix null reference in payment gateway","developer@company.com","qa@company.com","Sprint 1","6","2","Approved","https://dev.azure.com/org/proj/_git/repo/pullrequest/102","Themes: ErrorHandling"',
  ''
].join('\n');

@Component({
  selector: 'app-import-pull-requests-modal',
  imports: [IconComponent, MaskedUploadComponent],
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

  downloadSampleCsv(): void {
    downloadFile('sample-developer-prs.csv', new Blob([SAMPLE_CSV], { type: 'text/csv;charset=utf-8;' }));
  }
}
