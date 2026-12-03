import { Pipe, PipeTransform } from '@angular/core';

const formatter = new Intl.NumberFormat('fr-FR', { style: 'currency', currency: 'EUR' });

// Centimes -> "12,34 €"
@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  transform(cents: number | null | undefined): string {
    return formatter.format((cents ?? 0) / 100);
  }
}
