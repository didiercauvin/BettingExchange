import { Component, input } from '@angular/core';

// Score et pastille du temps de jeu : « 37' » (en direct), « Mi-temps », « Terminé » ou « À venir ».
// Le temps de jeu est simulé côté serveur (accéléré).
@Component({
  selector: 'app-match-clock',
  template: `
    @if (phase() !== 'NOT_STARTED' && home() !== null) { <b class="score">{{ home() }} - {{ away() }}</b> }
    @switch (phase()) {
      @case ('FIRST_HALF') { <span class="clock live"><i></i>{{ minute() }}'</span> }
      @case ('SECOND_HALF') { <span class="clock live"><i></i>{{ minute() }}'</span> }
      @case ('HALF_TIME') { <span class="clock ht">Mi-temps</span> }
      @case ('FINISHED') { <span class="clock done">Terminé</span> }
      @default { <span class="clock soon">À venir</span> }
    }
  `,
})
export class MatchClock {
  readonly phase = input.required<string>();
  readonly minute = input(0);
  readonly home = input<number | null>(null);
  readonly away = input<number | null>(null);
}
