import { Component, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  HttpClient,
  HttpHeaders,
  HttpErrorResponse
} from '@angular/common/http';
import { firstValueFrom } from 'rxjs';

interface AuthResponse {
  userId: string;
  name: string;
  email: string;
  accessToken: string;
  expiresAt: string;
}

interface Wallet {
  id: string;
  name: string;
  balance: number;
  color: string;
}

interface Transaction {
  id: string;
  description: string;
  amount: number;
  type: number;
  walletName: string;
  transactionDate: string;
}

interface Dashboard {
  month: string;
  totalBalance: number;
  income: number;
  expenses: number;
  monthlyResult: number;
  wallets: Wallet[];
  recentTransactions: Transaction[];
}

interface Couple {
  hasCouple: boolean;
  isLinked?: boolean;
  name?: string;
  status: string;
}

interface LoanEvent {
  id: string;
  type: string;
  amount: number;
  description: string;
  eventDate: string;
}

interface LoanItem {
  id: string;
  description: string;
  amount: number;
  outstandingAmount: number;
  isSettled: boolean;
  events: LoanEvent[];
}

interface Loan {
  id: string;
  description: string;
  status: string;
  isLender: boolean;
  originalAmount: number;
  outstandingAmount: number;
  repaidAmount: number;
  forgivenAmount: number;
  items: LoanItem[];
}

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [FormsModule, CurrencyPipe, DatePipe],
  templateUrl: './duo-shell.html',
  styleUrl: './duo-shell.scss'
})
export class DuoShell {
  private readonly http = inject(HttpClient);
  private accessToken = '';

  email = '';
  password = '';

  readonly userName = signal('');
  readonly dashboard = signal<Dashboard | null>(null);
  readonly couple = signal<Couple | null>(null);
  readonly loans = signal<Loan[]>([]);
  readonly loading = signal(false);
  readonly error = signal('');

  async login(): Promise<void> {
    if (this.loading()) return;

    this.loading.set(true);
    this.error.set('');

    try {
      const auth = await firstValueFrom(
        this.http.post<AuthResponse>('/api/auth/login', {
          email: this.email.trim(),
          password: this.password
        })
      );

      this.accessToken = auth.accessToken;

      const headers = new HttpHeaders({
        Authorization: `Bearer ${this.accessToken}`
      });

      const [dashboard, couple, loanData] =
        await Promise.all([
          firstValueFrom(
            this.http.get<Dashboard>(
              '/api/dashboard', { headers }
            )
          ),
          firstValueFrom(
            this.http.get<Couple>(
              '/api/couples/me', { headers }
            )
          ),
          firstValueFrom(
            this.http.get<{ loans: Loan[] }>(
              '/api/loans', { headers }
            )
          )
        ]);

      this.dashboard.set(dashboard);
      this.couple.set(couple);
      this.loans.set(loanData.loans);
      this.userName.set(auth.name);

    } catch (error: unknown) {
      this.logout();

      if (error instanceof HttpErrorResponse) {
        if (error.status === 401) {
          this.error.set('E-mail, senha ou sessão inválida.');
        } else if (error.status === 429) {
          this.error.set('Muitas tentativas. Tente novamente.');
        } else {
          this.error.set('Não foi possível conectar ao DUO.');
        }
      } else {
        this.error.set('Ocorreu um erro inesperado.');
      }
    } finally {
      this.password = '';
      this.loading.set(false);
    }
  }

  logout(): void {
    this.accessToken = '';
    this.email = '';
    this.password = '';
    this.userName.set('');
    this.dashboard.set(null);
    this.couple.set(null);
    this.loans.set([]);
    this.error.set('');
  }

  loanStatus(status: string): string {
    const labels: Record<string, string> = {
      PendingConfirmation: 'Aguardando confirmação',
      Open: 'Em aberto',
      PartiallySettled: 'Parcialmente quitado',
      Settled: 'Quitado',
      Rejected: 'Rejeitado',
      Cancelled: 'Cancelado'
    };

    return labels[status] ?? status;
  }

  transactionSign(type: number): string {
    if ([1, 5, 7].includes(type)) return '+';
    if ([2, 4, 6].includes(type)) return '-';
    return '';
  }
}