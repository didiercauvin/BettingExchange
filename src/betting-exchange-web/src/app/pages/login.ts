import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ApiService } from '../api.service';
import { User } from '../models';
import { SessionService } from '../session.service';

@Component({
  selector: 'app-login',
  imports: [FormsModule],
  template: `
    <div class="login-card">
      <h1>Connexion</h1>
      <p class="hint">Aucun mot de passe : choisissez un compte de démo ou saisissez un pseudo.
        Un pseudo inconnu crée automatiquement un compte avec 1&nbsp;000&nbsp;€.</p>

      <form (ngSubmit)="submit()">
        <label>Pseudo
          <input name="username" [(ngModel)]="username" autocomplete="off" autofocus
                 minlength="3" maxlength="20" placeholder="ex. alice">
        </label>
        <button type="submit" class="submit login" [disabled]="!username.trim() || busy()">Se connecter</button>
      </form>

      @if (error(); as e) {
        <p class="msg error">{{ e }}</p>
      }

      @if (demoUsers().length) {
        <h2>Comptes de démo</h2>
        <div class="chips">
          @for (u of demoUsers(); track u.id) {
            <button type="button" class="chip" [disabled]="busy()" (click)="loginAs(u.username)">
              {{ u.username }}@if (u.isAdmin) { <small>admin</small> }
            </button>
          }
        </div>
      }
    </div>
  `,
})
export class LoginPage implements OnInit {
  // Paramètre ?returnUrl=... (withComponentInputBinding)
  readonly returnUrl = input<string>();

  private readonly api = inject(ApiService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);

  protected username = '';
  protected readonly demoUsers = signal<User[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);

  ngOnInit(): void {
    this.api.getUsers().subscribe({
      next: users => this.demoUsers.set(users.filter(u => !u.isBot)),
      error: () => { /* la saisie libre reste possible */ },
    });
  }

  protected submit(): void {
    this.loginAs(this.username);
  }

  protected loginAs(username: string): void {
    if (!username.trim()) return;
    this.busy.set(true);
    this.error.set(null);
    this.api.login(username.trim()).subscribe({
      next: user => {
        this.session.login(user);
        this.router.navigateByUrl(this.returnUrl() || '/markets');
      },
      error: err => {
        this.busy.set(false);
        this.error.set(typeof err.error === 'string' && err.error ? err.error : 'Connexion impossible');
      },
    });
  }
}
