import { ANNA, BOB, SPRINT, select } from '../../../testing/squad-data.spec';
import { SquadHarness } from '../../../testing/squad-harness.spec';
import { MaskedUploadComponent } from './masked-upload.component';

describe('MaskedUploadComponent', () => {
  let squad: SquadHarness;

  beforeEach(() => (squad = new SquadHarness().load({ members: [ANNA, BOB], sprints: [SPRINT] })));
  afterEach(() => localStorage.clear());

  const FILE = new File(['ID,Title,Assigned To,Iteration,Tags\n1,Contoso,Eve,Contoso,vip\n2,B,Bob,One,\n3,C,,,\n4,D,,,\n5,E,,,\n'], 'contoso.csv');

  async function open(file: File | null) {
    const { fixture, component } = squad.render(MaskedUploadComponent, { file, kind: 'work-items' });
    await fixture.whenStable();
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const find = <T extends HTMLElement>(testId: string) => element.querySelector<T>(`[data-testid="${testId}"]`);
    return { fixture, component, element, find };
  }

  it('shows exactly what is sent, under a neutral file name', async () => {
    const { component, element, find } = await open(FILE);
    const sent = component.ready()!;

    expect(sent.name).toBe('work-items.csv');
    expect(await sent.text()).not.toMatch(/contoso|eve|vip/i);
    expect(find('mask-preview')!.textContent).toContain('Work item 1');
    expect(find('mask-preview')!.querySelectorAll('tbody tr').length).toBe(4);
    expect(element.textContent).toContain('5 rows in total, the first 4 are shown.');
    expect(find('columns-left-out')!.textContent).toContain('Tags');
    expect(find('sprints-left-out')!.textContent).toContain('Contoso');
  });

  it('remembers who somebody is, in this browser', async () => {
    const { fixture, component, find } = await open(FILE);
    const people = () => find('unknown-people')!.querySelector('select')!;
    expect(people().value).toBe('');

    people().value = 'm2';
    people().dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(await component.ready()!.text()).toContain('"1","Work item 1","Bob"');

    const later = await open(FILE);
    expect(later.find('unknown-people')!.querySelector('select')!.value).toBe('m2');
    later.component['choose']('eve', select(''));
    expect(await later.component.ready()!.text()).toContain('"1","Work item 1","E."');
    expect(localStorage.getItem('scrumpulse.import.people')).toBe('{}');
  });

  it('sends the original only when masking was switched off for this file', async () => {
    const { fixture, component, find } = await open(FILE);
    find<HTMLInputElement>('mask-toggle')!.click();
    fixture.detectChanges();
    expect(component.ready()).toBe(FILE);
    expect(find('mask-off')!.textContent).toContain('as it is');

    fixture.componentRef.setInput('file', new File(['ID\n7\n'], 'next.csv'));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(await component.ready()!.text()).toBe('"ID"\n"7"');
    expect(find('mask-off')).toBeNull();
  });

  it('has nothing to send for a file it cannot mask', async () => {
    expect((await open(null)).component.ready()).toBeNull();

    const unusable = await open(new File(['Title\nContoso'], 'x.csv'));
    expect(unusable.component.ready()).toBeNull();
    expect(unusable.find('mask-problem')!.textContent).toContain('no ID column');

    const unreadable = new File(['ID\n1'], 'x.csv');
    spyOn(unreadable, 'text').and.rejectWith(new Error('moved'));
    const failed = await open(unreadable);
    expect(failed.component.ready()).toBeNull();
    expect(failed.element.textContent).toContain('could not be read');
  });
});
