import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideStore } from '@ngrx/store';
import { KudosComponent } from './kudos.component';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { savesSucceed } from '../../testing/saves-succeed.spec';
import { appReducers } from '../../core/state';

describe('KudosComponent', () => {
  let component: KudosComponent;
  let fixture: ComponentFixture<KudosComponent>;
  let stateService: ScrumStateService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [KudosComponent],
      providers: [
        ScrumStateService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers)
      ]
    }).compileComponents();

    savesSucceed();
    fixture = TestBed.createComponent(KudosComponent);
    component = fixture.componentInstance;
    stateService = TestBed.inject(ScrumStateService);
    fixture.detectChanges();
  });

  it('should create the KudosComponent', () => {
    expect(component).toBeTruthy();
  });

  it('should map badge types to correct Lucide icon names', () => {
    const badges = ['ProblemSolver', 'TeamPlayer', 'GoalCrusher', 'QualityGuardian', 'InnovationStar', 'ClientShoutout'] as const;
    expect(badges.map(badge => component.getBadgeIcon(badge))).toEqual(['rocket', 'users', 'target', 'shield', 'sparkles', 'trophy']);
    expect(component.getBadgeIcon('FromAFutureVersion' as never)).toBe('award');
  });

  it('should safely read reaction emoji counts', () => {
    expect(component.getReactionCount({} as never, 'clap')).toBe(0);

    const cardWithReactions = {
      reactionEmojis: { clap: 4, heart: 2 }
    } as never;
    expect(component.getReactionCount(cardWithReactions, 'clap')).toBe(4);
    expect(component.getReactionCount(cardWithReactions, 'fire')).toBe(0);
  });

  it('should toggle kudos modal on trigger', () => {
    expect(component.showKudosModal()).toBeFalse();
    component.showKudosModal.set(true);
    expect(component.showKudosModal()).toBeTrue();
  });

  it('should dispatch giveKudos when onSaveKudos is called', () => {
    const sendSpy = spyOn(stateService, 'giveKudos');
    component.showKudosModal.set(true);

    component.onSaveKudos({
      senderId: 'm1',
      receiverId: 'm2',
      badge: 'TeamPlayer',
      message: 'Great collaboration on code reviews!'
    });

    expect(sendSpy).toHaveBeenCalledWith({
      senderId: 'm1',
      receiverId: 'm2',
      badge: 'TeamPlayer',
      message: 'Great collaboration on code reviews!'
    });
    expect(component.showKudosModal()).toBeFalse();
  });
});
