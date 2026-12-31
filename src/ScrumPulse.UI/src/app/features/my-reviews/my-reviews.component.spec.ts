import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideStore } from '@ngrx/store';
import { of, throwError } from 'rxjs';
import { MyReviewsComponent } from './my-reviews.component';
import { MemberSessionService } from '../../core/services/member-session.service';
import { appReducers } from '../../core/state';
import { MonthlyFeedback, SessionState } from '../../core/models/scrum.models';

describe('MyReviewsComponent', () => {
  let fixture: ComponentFixture<MyReviewsComponent>;

  const session = (memberName: string | null): SessionState => ({ isAuthenticated: true, teamId: 't1', role: 'Developer', memberName });
  const record = { id: 'f1', monthYear: '2026-09', scrumMasterFeedback: 'Well done', createdAtUtc: '2026-09-30T10:00:00Z' } as MonthlyFeedback;
  const text = () => fixture.nativeElement.textContent as string;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MyReviewsComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideStore(appReducers)]
    }).compileComponents();
  });

  function create(memberName: string | null): void {
    spyOn(TestBed.inject(MemberSessionService), 'getSession').and.returnValue(of(session(memberName)));
    fixture = TestBed.createComponent(MyReviewsComponent);
    fixture.detectChanges();
  }

  it('should ask for a code and request no records until the member signs in', () => {
    const getMyFeedback = spyOn(TestBed.inject(MemberSessionService), 'getMyFeedback').and.returnValue(of([record]));
    const signInMember = spyOn(TestBed.inject(MemberSessionService), 'signInMember').and.returnValue(of(session('Anna')));
    create(null);

    expect(fixture.nativeElement.querySelector('#memberSignInCode')).not.toBeNull();
    expect(getMyFeedback).not.toHaveBeenCalled();

    fixture.componentInstance.code.set(' ABCD ');
    fixture.componentInstance.signIn();
    fixture.detectChanges();

    expect(signInMember).toHaveBeenCalledWith('ABCD');
    expect(text()).toContain('Signed in as Anna');
    expect(text()).toContain('Well done');
  });

  it('should explain a rejected code', () => {
    spyOn(TestBed.inject(MemberSessionService), 'signInMember').and.returnValue(throwError(() => new Error('That code does not match anyone.')));
    create(null);

    fixture.componentInstance.code.set('WRONG');
    fixture.componentInstance.signIn();
    fixture.detectChanges();

    expect(text()).toContain('That code does not match anyone.');
    expect(fixture.componentInstance.isBusy()).toBeFalse();
  });

  it('should clear the records on sign-out', () => {
    spyOn(TestBed.inject(MemberSessionService), 'getMyFeedback').and.returnValue(of([record]));
    spyOn(TestBed.inject(MemberSessionService), 'signOutMember').and.returnValue(of(undefined));
    create('Anna');
    expect(text()).toContain('Well done');

    fixture.componentInstance.signOut();
    fixture.detectChanges();

    expect(text()).not.toContain('Well done');
    expect(fixture.componentInstance.records()).toEqual([]);
  });

  it('should explain a failed sign-out, and end a session that can no longer read records', () => {
    const getMyFeedback = spyOn(TestBed.inject(MemberSessionService), 'getMyFeedback').and.returnValue(of([record]));
    spyOn(TestBed.inject(MemberSessionService), 'signOutMember').and.returnValue(throwError(() => new Error('Offline')));
    spyOn(TestBed.inject(MemberSessionService), 'signInMember').and.returnValue(of(session('Anna')));
    create('Anna');
    fixture.componentInstance.signOut();
    expect([fixture.componentInstance.error(), fixture.componentInstance.memberName()]).toEqual(['Offline', 'Anna']);

    getMyFeedback.and.returnValue(throwError(() => new Error('Expired')));
    fixture.componentInstance.code.set('CODE');
    fixture.componentInstance.signIn();
    expect([fixture.componentInstance.error(), fixture.componentInstance.memberName()]).toEqual(['Expired', null]);
  });

  it('should ask for a code when the session cannot be checked', () => {
    spyOn(TestBed.inject(MemberSessionService), 'getSession').and.returnValue(throwError(() => new Error('Offline')));
    fixture = TestBed.createComponent(MyReviewsComponent);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('#memberSignInCode')).not.toBeNull();
  });
});
