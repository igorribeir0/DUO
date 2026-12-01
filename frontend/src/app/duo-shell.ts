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

interface StatementEntry extends Transaction {
  walletId: string;
  categoryId: string | null;
  categoryName: string;
  notes: string | null;
  date: string;
  updatedAt: string | null;
  canEdit: boolean;
  transferGroupId: string | null;
}

interface Statement {
  month: string;
  page: number;
  pageSize: number;
  total: number;
  transactions: StatementEntry[];
}

interface Dashboard {
  month: string;
  totalBalance: number;
  income: number;
  expenses: number;
  monthlyResult: number;
  wallets: Wallet[];
  recentTransactions: Transaction[];
  expensesByCategory: { categoryId: string | null; name: string; amount: number; percentage: number }[];
}

interface Couple {
  hasCouple: boolean;
  isLinked?: boolean;
  name?: string;
  status: string;
  members?: { userId: string; name: string; isMe: boolean }[];
  privacy?: Privacy;
  pendingInvitation?: { expiresAt: string } | null;
}

interface FinancialSummary {
  name: string;
  balance: number | null;
  income: number | null;
  expenses: number | null;
}

interface CoupleSummary {
  month: string;
  asOf: string;
  own: FinancialSummary;
  partner: FinancialSummary;
}

interface Privacy {
  shareBalance: boolean;
  shareIncome: boolean;
  shareExpenses: boolean;
}

interface Category {
  id: string;
  name: string;
  type: number;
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
  registerName = '';
  registering = false;
  tab: 'home' | 'finance' | 'couple' | 'loans' = 'home';
  panel: 'wallet' | 'category' | 'transaction' | 'transfer' | 'loan' | '' = '';
  walletForm = { name: '', type: 4, initialBalance: 0 as number | null, color: '#173f35' };
  categoryForm = { name: '', type: 2, icon: 'wallet', color: '#173f35' };
  transactionForm = { walletId: '', categoryId: '', description: '', amount: null as number | null, type: 2, date: '', notes: '' };
  editingEntry: StatementEntry | null = null;
  transferForm = { sourceWalletId: '', destinationWalletId: '', amount: null as number | null, description: '', date: '', notes: '' };
  private transferRequestId = '';
  coupleName = '';
  inviteInput = '';
  readonly invitation = signal<{ token: string; expiresAt: string } | null>(null);
  privacy: Privacy = { shareBalance: false, shareIncome: false, shareExpenses: false };
  loanForm = { description: '', notes: '', dueDate: '', items: [{ description: '', amount: null as number | null }] };
  eventForm: { loanId: string; itemId: string; kind: 'repayment' | 'forgive'; amount: number | null; description: string; limit: number } | null = null;
  readonly categories = signal<Category[]>([]);
  readonly statement = signal<Statement | null>(null);
  statementMonth = '';
  readonly notice = signal('');
  readonly needsRefresh = signal(false);
  private expiryTimer: ReturnType<typeof setTimeout> | undefined;
  private session = 0;

  readonly balanceHidden = signal(false);
  readonly userName = signal('');

  toggleBalance(): void {
    this.balanceHidden.update(value => !value);
  }

  get firstName(): string {
    return this.userName().trim().split(/\s+/)[0] || 'você';
  }

  categoryColor(index: number): string {
    return ['#287f65', '#729c81', '#bc8750', '#6482ad', '#a280b6', '#83908a'][index % 6];
  }

  chartWidth(value: number): number {
    return Math.max(0, Math.min(100, Number.isFinite(value) ? value : 0));
  }

  walletLabel(wallet: Wallet): string {
    return wallet.name.trim().slice(0, 2).toUpperCase() || 'R
  readonly dashboard = signal<Dashboard | null>(null);
  readonly couple = signal<Couple | null>(null);
  readonly coupleSummary = signal<CoupleSummary | null>(null);
  readonly coupleSummaryMessage = signal('');
  private summaryTimer: ReturnType<typeof setTimeout> | undefined;
  private clearCoupleSummary(): void {
    clearTimeout(this.summaryTimer);
    this.coupleSummary.set(null);
    this.coupleSummaryMessage.set('');
  }
  readonly loans = signal<Loan[]>([]);
  readonly loading = signal(false);
  readonly error = signal('');

  private authHeaders() {
    return { headers: new HttpHeaders({ Authorization: 'Bearer ' + this.accessToken }) };
  }

  private async refresh(): Promise<void> {
    this.clearCoupleSummary();
    const session = this.session;
    const options = this.authHeaders();
    const [dashboard, couple, loanData, categories, statement] = await Promise.all([
      firstValueFrom(this.http.get<Dashboard>('/api/dashboard', options)),
      firstValueFrom(this.http.get<Couple>('/api/couples/me', options)),
      firstValueFrom(this.http.get<{ loans: Loan[] }>('/api/loans?pageSize=100', options)),
      firstValueFrom(this.http.get<Category[]>('/api/categories', options)),
      this.fetchStatement(1)
    ]);
    if (session !== this.session) return;
    this.dashboard.set(dashboard);
    this.couple.set(couple);
    this.loans.set(loanData.loans);
    this.categories.set(categories);
    this.statement.set(statement);
    this.statementMonth = statement.month;
    this.privacy = { ...(couple.privacy ?? { shareBalance: false, shareIncome: false, shareExpenses: false }) };
    if (couple.status !== 'PendingInvitation') this.invitation.set(null);
    this.needsRefresh.set(false);
    if (this.tab === 'couple' && couple.isLinked) {
      await this.refreshCoupleSummary(session, dashboard.month);
    }
  }

  private async refreshCoupleSummary(session: number, month: string): Promise<void> {
    try {
      const summary = await firstValueFrom(this.http.get<CoupleSummary>(
        '/api/couples/dashboard?month=' + encodeURIComponent(month), this.authHeaders()
      ));
      if (session !== this.session || this.tab !== 'couple') return;
      this.coupleSummary.set(summary);
      this.summaryTimer = setTimeout(() => {
        this.coupleSummary.set(null);
        this.coupleSummaryMessage.set('Resumo ocultado para proteger a privacidade. Atualize para consultar novamente.');
      }, 60000);
    } catch (error: unknown) {
      if (session !== this.session || this.tab !== 'couple') return;
      if (error instanceof HttpErrorResponse && error.status === 401) {
        this.handleFailure(error);
        return;
      }
      this.coupleSummaryMessage.set('Resumo compartilhado indisponível. Atualize os dados para tentar novamente.');
    }
  }

  private message(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 401) return 'E-mail, senha ou sessão inválida. Entre novamente.';
      if (error.status === 403) return 'Você não tem permissão para esta operação.';
      if (error.status === 429) return 'Muitas tentativas. Tente novamente em instantes.';
      if (error.status === 0 || error.status >= 500) return 'Não foi possível confirmar a operação. Consulte os dados antes de tentar novamente.';
      const body = error.error;
      if (body && typeof body.message === 'string') {
        const details = Array.isArray(body.errors) ? body.errors.filter((x: unknown) => typeof x === 'string').join(' ') : '';
        return [body.message, details].filter(Boolean).join(' ');
      }
      if (error.status === 404) return 'Registro não encontrado.';
      if (error.status === 409) return 'Operação em conflito com os dados atuais.';
      if (error.status === 400) return 'Confira os dados informados.';
    }
    return 'Ocorreu um erro inesperado.';
  }

  async login(): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    const session = ++this.session;
    try {
      const auth = await firstValueFrom(this.http.post<AuthResponse>('/api/auth/login', {
        email: this.email.trim(), password: this.password
      }));
      if (session !== this.session) return;
      this.accessToken = auth.accessToken;
      await this.refresh();
      if (session !== this.session) return;
      this.userName.set(auth.name);
      const ttl = Date.parse(auth.expiresAt) - Date.now();
      if (!Number.isFinite(ttl) || ttl <= 0) {
        this.logout();
        this.error.set('Sessão expirada. Entre novamente.');
        return;
      }
      this.expiryTimer = setTimeout(() => {
        this.logout();
        this.error.set('Sua sessão expirou. Entre novamente.');
      }, ttl);
    } catch (error: unknown) {
      if (session === this.session) {
        this.logout();
        this.error.set(this.message(error));
      }
    } finally {
      this.password = '';
      this.loading.set(false);
    }
  }

  async register(): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      await firstValueFrom(this.http.post('/api/auth/register', {
        name: this.registerName.trim(), email: this.email.trim(), password: this.password
      }));
      this.registering = false;
      this.registerName = '';
      this.notice.set('Conta criada! Entre com seu e-mail e senha.');
    } catch (error: unknown) {
      this.error.set(this.message(error));
    } finally {
      this.password = '';
      this.loading.set(false);
    }
  }

  toggleRegister(): void {
    this.registering = !this.registering;
    this.error.set('');
    this.notice.set('');
    this.password = '';
  }

  logout(): void {
    this.balanceHidden.set(false);
    this.session++;
    clearTimeout(this.expiryTimer);
    this.accessToken = '';
    this.email = '';
    this.password = '';
    this.registerName = '';
    this.registering = false;
    this.userName.set('');
    this.dashboard.set(null);
    this.couple.set(null);
    this.clearCoupleSummary();
    this.loans.set([]);
    this.categories.set([]);
    this.statement.set(null);
    this.statementMonth = '';
    this.invitation.set(null);
    this.error.set('');
    this.notice.set('');
    this.needsRefresh.set(false);
    this.tab = 'home';
    this.panel = '';
    this.coupleName = '';
    this.inviteInput = '';
    this.privacy = { shareBalance: false, shareIncome: false, shareExpenses: false };
    this.resetForms();
  }

  private resetForms(): void {
    this.editingEntry = null;
    this.resetTransfer();
    this.walletForm = { name: '', type: 4, initialBalance: 0, color: '#173f35' };
    this.categoryForm = { name: '', type: 2, icon: 'wallet', color: '#173f35' };
    this.transactionForm = { walletId: '', categoryId: '', description: '', amount: null, type: 2, date: '', notes: '' };
    this.loanForm = { description: '', notes: '', dueDate: '', items: [{ description: '', amount: null }] };
    this.eventForm = null;
  }

  selectTab(tab: typeof this.tab): void {
    if (this.loading()) return;
    this.clearCoupleSummary();
    this.tab = tab;
    window.scrollTo({ top: 0, behavior: 'instant' });
    this.panel = '';
    this.editingEntry = null;
    this.eventForm = null;
    if (tab === 'couple') void this.reload();
  }

  openPanel(panel: typeof this.panel, type = 2): void {
    this.clearCoupleSummary();
    this.editingEntry = null;
    this.panel = panel;
    this.tab = panel === 'loan' ? 'loans' : 'finance';
    if (panel === 'transaction') {
      this.transactionForm = { walletId: this.dashboard()?.wallets[0]?.id ?? '', categoryId: '', description: '', amount: null, type, date: '', notes: '' };
    }
    if (panel === 'transfer' && !this.transferRequestId) {
      const wallets = this.dashboard()?.wallets ?? [];
      this.transferForm.sourceWalletId = wallets[0]?.id ?? '';
      this.transferForm.destinationWalletId = wallets[1]?.id ?? '';
    }
  }

  closePanel(): void {
    this.panel = '';
    this.editingEntry = null;
  }

  private validAmount(value: number | null, signed = false): value is number {
    return value !== null && Number.isFinite(value) && (signed || value > 0) &&
      Math.abs(value) <= 999999999.99 && Math.abs(value * 100 - Math.round(value * 100)) < 0.0001;
  }

  private invalid(message: string): void {
    this.error.set(message);
    this.notice.set('');
  }

  async reload(): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    const session = this.session;
    try {
      await this.refresh();
    } catch (error: unknown) {
      if (session === this.session) this.handleFailure(error);
    } finally {
      this.loading.set(false);
    }
  }

  private fetchStatement(page: number): Promise<Statement> {
    const month = this.statementMonth ? '&month=' + encodeURIComponent(this.statementMonth) : '';
    return firstValueFrom(this.http.get<Statement>('/api/transactions?pageSize=20&page=' + page + month, this.authHeaders()));
  }

  async loadStatement(page = 1): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    const session = this.session;
    try {
      const data = await this.fetchStatement(page);
      if (session !== this.session) return;
      this.statement.set(data);
      this.statementMonth = data.month;
    } catch (error: unknown) {
      if (session === this.session) this.handleFailure(error);
    } finally {
      this.loading.set(false);
    }
  }

  private handleFailure(error: unknown): void {
    if (error instanceof HttpErrorResponse && error.status === 401) this.logout();
    this.error.set(this.message(error));
  }

  private async mutate<T>(request: () => Promise<T>, success: string, after?: (data: T) => void): Promise<void> {
    if (this.loading() || this.needsRefresh()) return;
    this.loading.set(true);
    this.notice.set('');
    this.error.set('');
    const session = this.session;
    try {
      let result: T;
      try {
        result = await request();
      } catch (error: unknown) {
        if (session !== this.session) return;
        if (error instanceof HttpErrorResponse && (error.status === 0 || error.status >= 500)) {
          this.needsRefresh.set(true);
        }
        this.handleFailure(error);
        return;
      }
      if (session !== this.session) return;
      after?.(result);
      this.notice.set(success);
      try {
        await this.refresh();
      } catch (error: unknown) {
        if (session !== this.session) return;
        if (error instanceof HttpErrorResponse && error.status === 401) {
          this.handleFailure(error);
          return;
        }
        this.needsRefresh.set(true);
        this.error.set('Operação salva, mas não foi possível atualizar os dados. Atualize antes de continuar.');
      }
    } finally {
      this.loading.set(false);
    }
  }

  private post<T>(path: string, body: unknown = null): Promise<T> {
    return firstValueFrom(this.http.post<T>('/api/' + path, body, this.authHeaders()));
  }

  createWallet(): void {
    const f = this.walletForm;
    if (!f.name.trim() || !this.validAmount(f.initialBalance, true)) return this.invalid('Informe o nome e um saldo inicial válido.');
    void this.mutate(() => this.post('wallets', { ...f, name: f.name.trim() }), 'Carteira criada.', () => {
      this.walletForm = { name: '', type: 4, initialBalance: 0, color: '#173f35' };
      this.panel = '';
    });
  }

  createCategory(): void {
    const f = this.categoryForm;
    if (!f.name.trim()) return this.invalid('Informe o nome da categoria.');
    void this.mutate(() => this.post('categories', { ...f, name: f.name.trim() }), 'Categoria criada.', () => {
      this.categoryForm.name = '';
      this.panel = '';
    });
  }

  filteredCategories(): Category[] {
    return this.categories().filter(x => x.type === this.transactionForm.type);
  }

  createTransaction(): void {
    const f = this.transactionForm;
    if (!f.walletId || !f.description.trim() || !this.validAmount(f.amount)) return this.invalid('Informe carteira, descrição e valor positivo com até duas casas decimais.');
    const body = { ...f, description: f.description.trim(), categoryId: f.categoryId || null, date: f.date || null };
    const entry = this.editingEntry;
    void this.mutate(
      () => entry
        ? firstValueFrom(this.http.put('/api/transactions/' + entry.id, { ...body, expectedUpdatedAt: entry.updatedAt }, this.authHeaders()))
        : this.post('transactions', body),
      entry ? 'Movimentação atualizada.' : 'Movimentação registrada.',
      () => {
        this.transactionForm = { walletId: '', categoryId: '', description: '', amount: null, type: 2, date: '', notes: '' };
        this.closePanel();
      });
  }

  editTransaction(entry: StatementEntry): void {
    if (!entry.canEdit || this.loading() || this.needsRefresh()) return;
    this.openPanel('transaction', entry.type);
    this.editingEntry = entry;
    this.transactionForm = {
      walletId: entry.walletId, categoryId: entry.categoryId ?? '',
      description: entry.description, amount: entry.amount, type: entry.type,
      date: entry.date, notes: entry.notes ?? ''
    };
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  deleteTransaction(entry: StatementEntry): void {
    if (!entry.canEdit || !window.confirm('Excluir esta movimentação? O saldo será recalculado.')) return;
    const query = entry.updatedAt ? '?expectedUpdatedAt=' + encodeURIComponent(entry.updatedAt) : '';
    void this.mutate(() => firstValueFrom(this.http.delete('/api/transactions/' + entry.id + query, this.authHeaders())),
      'Movimentação excluída.', () => this.closePanel());
  }

  private resetTransfer(): void {
    this.transferRequestId = '';
    this.transferForm = { sourceWalletId: '', destinationWalletId: '', amount: null, description: '', date: '', notes: '' };
  }

  createTransfer(): void {
    const f = this.transferForm;
    if (!f.sourceWalletId || !f.destinationWalletId || f.sourceWalletId === f.destinationWalletId || !this.validAmount(f.amount)) {
      return this.invalid('Selecione carteiras diferentes e informe um valor positivo.');
    }
    if (this.loading() || this.needsRefresh()) return;
    if (!this.transferRequestId) {
      if (!globalThis.crypto?.randomUUID) return this.invalid('Use uma conexão segura para registrar a transferência.');
      this.transferRequestId = globalThis.crypto.randomUUID();
    }
    const requestId = this.transferRequestId;
    void this.mutate(() => this.post('transactions/transfers', { ...f, date: f.date || null, requestId }),
      'Transferência registrada. O saldo total não mudou.', () => {
        this.resetTransfer();
        this.closePanel();
      });
  }

  startNewTransfer(): void {
    if (this.transferRequestId && !window.confirm('Confira o extrato antes de iniciar outra transferência. Uma tentativa anterior pode ter sido registrada. Continuar?')) return;
    this.resetTransfer();
    this.openPanel('transfer');
  }

  cancelTransfer(entry: StatementEntry): void {
    if (!entry.transferGroupId || ![8, 9].includes(entry.type)) return;
    if (!window.confirm('Cancelar a transferência nas duas carteiras?')) return;
    void this.mutate(() => firstValueFrom(this.http.delete('/api/transactions/transfers/' + entry.transferGroupId, this.authHeaders())),
      'Transferência cancelada.', () => this.closePanel());
  }

  createInvite(): void {
    if (this.coupleName.trim().length < 2) return this.invalid('Informe um nome para o casal.');
    void this.mutate(() => this.post<{ token: string; expiresAt: string }>('couples/invite', { name: this.coupleName.trim() }), 'Convite criado. Compartilhe o código somente com seu parceiro.', data => {
      this.invitation.set(data);
      this.coupleName = '';
    });
  }

  acceptInvite(): void {
    const token = this.inviteInput.trim();
    if (!/^[a-f0-9]{64}$/i.test(token)) return this.invalid('Informe um código de convite válido.');
    void this.mutate(() => this.post('couples/accept', { token }), 'Contas vinculadas.', () => {
      this.inviteInput = '';
    });
  }

  cancelInvite(): void {
    if (!window.confirm('Cancelar este convite?')) return;
    void this.mutate(() => this.post('couples/cancel'), 'Convite cancelado.', () => this.invitation.set(null));
  }

  savePrivacy(): void {
    void this.mutate(() => firstValueFrom(this.http.put('/api/couples/privacy', this.privacy, this.authHeaders())), 'Preferências de privacidade salvas.');
  }

  addLoanItem(): void {
    if (this.loanForm.items.length < 50) this.loanForm.items.push({ description: '', amount: null });
  }

  removeLoanItem(index: number): void {
    if (this.loanForm.items.length > 1) this.loanForm.items.splice(index, 1);
  }

  createLoan(): void {
    const f = this.loanForm;
    if (!f.description.trim() || !f.items.length || f.items.some(i => !i.description.trim() || !this.validAmount(i.amount))) return this.invalid('Informe a descrição e valores positivos para todos os itens.');
    void this.mutate(() => this.post('loans', { ...f, dueDate: f.dueDate || null }), 'Empréstimo enviado para confirmação.', () => {
      this.loanForm = { description: '', notes: '', dueDate: '', items: [{ description: '', amount: null }] };
      this.panel = '';
    });
  }

  loanAction(loan: Loan, action: 'confirm' | 'reject' | 'cancel'): void {
    const label = { confirm: 'Confirmar a dívida', reject: 'Rejeitar a dívida', cancel: 'Cancelar o empréstimo' }[action];
    if (!window.confirm(label + '?')) return;
    void this.mutate(() => this.post('loans/' + loan.id + '/' + action), 'Empréstimo atualizado.');
  }

  startEvent(loan: Loan, item: LoanItem, kind: 'repayment' | 'forgive'): void {
    this.eventForm = { loanId: loan.id, itemId: item.id, kind, amount: null, description: '', limit: item.outstandingAmount };
  }

  saveEvent(): void {
    const f = this.eventForm;
    if (!f || !this.validAmount(f.amount) || f.amount > f.limit) return this.invalid('Informe um valor positivo que não exceda o saldo do item.');
    if (!window.confirm(f.kind === 'forgive' ? 'Confirmar o perdão deste valor?' : 'Confirmar o recebimento deste valor?')) return;
    void this.mutate(() => this.post('loans/' + f.loanId + '/items/' + f.itemId + '/' + f.kind, {
      amount: f.amount, description: f.description
    }), f.kind === 'forgive' ? 'Perdão registrado.' : 'Devolução registrada.', () => this.eventForm = null);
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
    if ([1, 5, 7, 9].includes(type)) return '+';
    if ([2, 4, 6, 8].includes(type)) return '-';
    return '';
  }
};
  }
  readonly dashboard = signal<Dashboard | null>(null);
  readonly couple = signal<Couple | null>(null);
  readonly coupleSummary = signal<CoupleSummary | null>(null);
  readonly coupleSummaryMessage = signal('');
  private summaryTimer: ReturnType<typeof setTimeout> | undefined;
  private clearCoupleSummary(): void {
    clearTimeout(this.summaryTimer);
    this.coupleSummary.set(null);
    this.coupleSummaryMessage.set('');
  }
  readonly loans = signal<Loan[]>([]);
  readonly loading = signal(false);
  readonly error = signal('');

  private authHeaders() {
    return { headers: new HttpHeaders({ Authorization: 'Bearer ' + this.accessToken }) };
  }

  private async refresh(): Promise<void> {
    this.clearCoupleSummary();
    const session = this.session;
    const options = this.authHeaders();
    const [dashboard, couple, loanData, categories, statement] = await Promise.all([
      firstValueFrom(this.http.get<Dashboard>('/api/dashboard', options)),
      firstValueFrom(this.http.get<Couple>('/api/couples/me', options)),
      firstValueFrom(this.http.get<{ loans: Loan[] }>('/api/loans?pageSize=100', options)),
      firstValueFrom(this.http.get<Category[]>('/api/categories', options)),
      this.fetchStatement(1)
    ]);
    if (session !== this.session) return;
    this.dashboard.set(dashboard);
    this.couple.set(couple);
    this.loans.set(loanData.loans);
    this.categories.set(categories);
    this.statement.set(statement);
    this.statementMonth = statement.month;
    this.privacy = { ...(couple.privacy ?? { shareBalance: false, shareIncome: false, shareExpenses: false }) };
    if (couple.status !== 'PendingInvitation') this.invitation.set(null);
    this.needsRefresh.set(false);
    if (this.tab === 'couple' && couple.isLinked) {
      await this.refreshCoupleSummary(session, dashboard.month);
    }
  }

  private async refreshCoupleSummary(session: number, month: string): Promise<void> {
    try {
      const summary = await firstValueFrom(this.http.get<CoupleSummary>(
        '/api/couples/dashboard?month=' + encodeURIComponent(month), this.authHeaders()
      ));
      if (session !== this.session || this.tab !== 'couple') return;
      this.coupleSummary.set(summary);
      this.summaryTimer = setTimeout(() => {
        this.coupleSummary.set(null);
        this.coupleSummaryMessage.set('Resumo ocultado para proteger a privacidade. Atualize para consultar novamente.');
      }, 60000);
    } catch (error: unknown) {
      if (session !== this.session || this.tab !== 'couple') return;
      if (error instanceof HttpErrorResponse && error.status === 401) {
        this.handleFailure(error);
        return;
      }
      this.coupleSummaryMessage.set('Resumo compartilhado indisponível. Atualize os dados para tentar novamente.');
    }
  }

  private message(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 401) return 'E-mail, senha ou sessão inválida. Entre novamente.';
      if (error.status === 403) return 'Você não tem permissão para esta operação.';
      if (error.status === 429) return 'Muitas tentativas. Tente novamente em instantes.';
      if (error.status === 0 || error.status >= 500) return 'Não foi possível confirmar a operação. Consulte os dados antes de tentar novamente.';
      const body = error.error;
      if (body && typeof body.message === 'string') {
        const details = Array.isArray(body.errors) ? body.errors.filter((x: unknown) => typeof x === 'string').join(' ') : '';
        return [body.message, details].filter(Boolean).join(' ');
      }
      if (error.status === 404) return 'Registro não encontrado.';
      if (error.status === 409) return 'Operação em conflito com os dados atuais.';
      if (error.status === 400) return 'Confira os dados informados.';
    }
    return 'Ocorreu um erro inesperado.';
  }

  async login(): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    const session = ++this.session;
    try {
      const auth = await firstValueFrom(this.http.post<AuthResponse>('/api/auth/login', {
        email: this.email.trim(), password: this.password
      }));
      if (session !== this.session) return;
      this.accessToken = auth.accessToken;
      await this.refresh();
      if (session !== this.session) return;
      this.userName.set(auth.name);
      const ttl = Date.parse(auth.expiresAt) - Date.now();
      if (!Number.isFinite(ttl) || ttl <= 0) {
        this.logout();
        this.error.set('Sessão expirada. Entre novamente.');
        return;
      }
      this.expiryTimer = setTimeout(() => {
        this.logout();
        this.error.set('Sua sessão expirou. Entre novamente.');
      }, ttl);
    } catch (error: unknown) {
      if (session === this.session) {
        this.logout();
        this.error.set(this.message(error));
      }
    } finally {
      this.password = '';
      this.loading.set(false);
    }
  }

  async register(): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      await firstValueFrom(this.http.post('/api/auth/register', {
        name: this.registerName.trim(), email: this.email.trim(), password: this.password
      }));
      this.registering = false;
      this.registerName = '';
      this.notice.set('Conta criada! Entre com seu e-mail e senha.');
    } catch (error: unknown) {
      this.error.set(this.message(error));
    } finally {
      this.password = '';
      this.loading.set(false);
    }
  }

  toggleRegister(): void {
    this.registering = !this.registering;
    this.error.set('');
    this.notice.set('');
    this.password = '';
  }

  logout(): void {
    this.session++;
    clearTimeout(this.expiryTimer);
    this.accessToken = '';
    this.email = '';
    this.password = '';
    this.registerName = '';
    this.registering = false;
    this.userName.set('');
    this.dashboard.set(null);
    this.couple.set(null);
    this.clearCoupleSummary();
    this.loans.set([]);
    this.categories.set([]);
    this.statement.set(null);
    this.statementMonth = '';
    this.invitation.set(null);
    this.error.set('');
    this.notice.set('');
    this.needsRefresh.set(false);
    this.tab = 'home';
    this.panel = '';
    this.coupleName = '';
    this.inviteInput = '';
    this.privacy = { shareBalance: false, shareIncome: false, shareExpenses: false };
    this.resetForms();
  }

  private resetForms(): void {
    this.editingEntry = null;
    this.resetTransfer();
    this.walletForm = { name: '', type: 4, initialBalance: 0, color: '#173f35' };
    this.categoryForm = { name: '', type: 2, icon: 'wallet', color: '#173f35' };
    this.transactionForm = { walletId: '', categoryId: '', description: '', amount: null, type: 2, date: '', notes: '' };
    this.loanForm = { description: '', notes: '', dueDate: '', items: [{ description: '', amount: null }] };
    this.eventForm = null;
  }

  selectTab(tab: typeof this.tab): void {
    if (this.loading()) return;
    this.clearCoupleSummary();
    this.tab = tab;
    this.panel = '';
    this.editingEntry = null;
    this.eventForm = null;
    if (tab === 'couple') void this.reload();
  }

  openPanel(panel: typeof this.panel, type = 2): void {
    this.clearCoupleSummary();
    this.editingEntry = null;
    this.panel = panel;
    this.tab = panel === 'loan' ? 'loans' : 'finance';
    if (panel === 'transaction') {
      this.transactionForm = { walletId: this.dashboard()?.wallets[0]?.id ?? '', categoryId: '', description: '', amount: null, type, date: '', notes: '' };
    }
    if (panel === 'transfer' && !this.transferRequestId) {
      const wallets = this.dashboard()?.wallets ?? [];
      this.transferForm.sourceWalletId = wallets[0]?.id ?? '';
      this.transferForm.destinationWalletId = wallets[1]?.id ?? '';
    }
  }

  closePanel(): void {
    this.panel = '';
    this.editingEntry = null;
  }

  private validAmount(value: number | null, signed = false): value is number {
    return value !== null && Number.isFinite(value) && (signed || value > 0) &&
      Math.abs(value) <= 999999999.99 && Math.abs(value * 100 - Math.round(value * 100)) < 0.0001;
  }

  private invalid(message: string): void {
    this.error.set(message);
    this.notice.set('');
  }

  async reload(): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    const session = this.session;
    try {
      await this.refresh();
    } catch (error: unknown) {
      if (session === this.session) this.handleFailure(error);
    } finally {
      this.loading.set(false);
    }
  }

  private fetchStatement(page: number): Promise<Statement> {
    const month = this.statementMonth ? '&month=' + encodeURIComponent(this.statementMonth) : '';
    return firstValueFrom(this.http.get<Statement>('/api/transactions?pageSize=20&page=' + page + month, this.authHeaders()));
  }

  async loadStatement(page = 1): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    const session = this.session;
    try {
      const data = await this.fetchStatement(page);
      if (session !== this.session) return;
      this.statement.set(data);
      this.statementMonth = data.month;
    } catch (error: unknown) {
      if (session === this.session) this.handleFailure(error);
    } finally {
      this.loading.set(false);
    }
  }

  private handleFailure(error: unknown): void {
    if (error instanceof HttpErrorResponse && error.status === 401) this.logout();
    this.error.set(this.message(error));
  }

  private async mutate<T>(request: () => Promise<T>, success: string, after?: (data: T) => void): Promise<void> {
    if (this.loading() || this.needsRefresh()) return;
    this.loading.set(true);
    this.notice.set('');
    this.error.set('');
    const session = this.session;
    try {
      let result: T;
      try {
        result = await request();
      } catch (error: unknown) {
        if (session !== this.session) return;
        if (error instanceof HttpErrorResponse && (error.status === 0 || error.status >= 500)) {
          this.needsRefresh.set(true);
        }
        this.handleFailure(error);
        return;
      }
      if (session !== this.session) return;
      after?.(result);
      this.notice.set(success);
      try {
        await this.refresh();
      } catch (error: unknown) {
        if (session !== this.session) return;
        if (error instanceof HttpErrorResponse && error.status === 401) {
          this.handleFailure(error);
          return;
        }
        this.needsRefresh.set(true);
        this.error.set('Operação salva, mas não foi possível atualizar os dados. Atualize antes de continuar.');
      }
    } finally {
      this.loading.set(false);
    }
  }

  private post<T>(path: string, body: unknown = null): Promise<T> {
    return firstValueFrom(this.http.post<T>('/api/' + path, body, this.authHeaders()));
  }

  createWallet(): void {
    const f = this.walletForm;
    if (!f.name.trim() || !this.validAmount(f.initialBalance, true)) return this.invalid('Informe o nome e um saldo inicial válido.');
    void this.mutate(() => this.post('wallets', { ...f, name: f.name.trim() }), 'Carteira criada.', () => {
      this.walletForm = { name: '', type: 4, initialBalance: 0, color: '#173f35' };
      this.panel = '';
    });
  }

  createCategory(): void {
    const f = this.categoryForm;
    if (!f.name.trim()) return this.invalid('Informe o nome da categoria.');
    void this.mutate(() => this.post('categories', { ...f, name: f.name.trim() }), 'Categoria criada.', () => {
      this.categoryForm.name = '';
      this.panel = '';
    });
  }

  filteredCategories(): Category[] {
    return this.categories().filter(x => x.type === this.transactionForm.type);
  }

  createTransaction(): void {
    const f = this.transactionForm;
    if (!f.walletId || !f.description.trim() || !this.validAmount(f.amount)) return this.invalid('Informe carteira, descrição e valor positivo com até duas casas decimais.');
    const body = { ...f, description: f.description.trim(), categoryId: f.categoryId || null, date: f.date || null };
    const entry = this.editingEntry;
    void this.mutate(
      () => entry
        ? firstValueFrom(this.http.put('/api/transactions/' + entry.id, { ...body, expectedUpdatedAt: entry.updatedAt }, this.authHeaders()))
        : this.post('transactions', body),
      entry ? 'Movimentação atualizada.' : 'Movimentação registrada.',
      () => {
        this.transactionForm = { walletId: '', categoryId: '', description: '', amount: null, type: 2, date: '', notes: '' };
        this.closePanel();
      });
  }

  editTransaction(entry: StatementEntry): void {
    if (!entry.canEdit || this.loading() || this.needsRefresh()) return;
    this.openPanel('transaction', entry.type);
    this.editingEntry = entry;
    this.transactionForm = {
      walletId: entry.walletId, categoryId: entry.categoryId ?? '',
      description: entry.description, amount: entry.amount, type: entry.type,
      date: entry.date, notes: entry.notes ?? ''
    };
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  deleteTransaction(entry: StatementEntry): void {
    if (!entry.canEdit || !window.confirm('Excluir esta movimentação? O saldo será recalculado.')) return;
    const query = entry.updatedAt ? '?expectedUpdatedAt=' + encodeURIComponent(entry.updatedAt) : '';
    void this.mutate(() => firstValueFrom(this.http.delete('/api/transactions/' + entry.id + query, this.authHeaders())),
      'Movimentação excluída.', () => this.closePanel());
  }

  private resetTransfer(): void {
    this.transferRequestId = '';
    this.transferForm = { sourceWalletId: '', destinationWalletId: '', amount: null, description: '', date: '', notes: '' };
  }

  createTransfer(): void {
    const f = this.transferForm;
    if (!f.sourceWalletId || !f.destinationWalletId || f.sourceWalletId === f.destinationWalletId || !this.validAmount(f.amount)) {
      return this.invalid('Selecione carteiras diferentes e informe um valor positivo.');
    }
    if (this.loading() || this.needsRefresh()) return;
    if (!this.transferRequestId) {
      if (!globalThis.crypto?.randomUUID) return this.invalid('Use uma conexão segura para registrar a transferência.');
      this.transferRequestId = globalThis.crypto.randomUUID();
    }
    const requestId = this.transferRequestId;
    void this.mutate(() => this.post('transactions/transfers', { ...f, date: f.date || null, requestId }),
      'Transferência registrada. O saldo total não mudou.', () => {
        this.resetTransfer();
        this.closePanel();
      });
  }

  startNewTransfer(): void {
    if (this.transferRequestId && !window.confirm('Confira o extrato antes de iniciar outra transferência. Uma tentativa anterior pode ter sido registrada. Continuar?')) return;
    this.resetTransfer();
    this.openPanel('transfer');
  }

  cancelTransfer(entry: StatementEntry): void {
    if (!entry.transferGroupId || ![8, 9].includes(entry.type)) return;
    if (!window.confirm('Cancelar a transferência nas duas carteiras?')) return;
    void this.mutate(() => firstValueFrom(this.http.delete('/api/transactions/transfers/' + entry.transferGroupId, this.authHeaders())),
      'Transferência cancelada.', () => this.closePanel());
  }

  createInvite(): void {
    if (this.coupleName.trim().length < 2) return this.invalid('Informe um nome para o casal.');
    void this.mutate(() => this.post<{ token: string; expiresAt: string }>('couples/invite', { name: this.coupleName.trim() }), 'Convite criado. Compartilhe o código somente com seu parceiro.', data => {
      this.invitation.set(data);
      this.coupleName = '';
    });
  }

  acceptInvite(): void {
    const token = this.inviteInput.trim();
    if (!/^[a-f0-9]{64}$/i.test(token)) return this.invalid('Informe um código de convite válido.');
    void this.mutate(() => this.post('couples/accept', { token }), 'Contas vinculadas.', () => {
      this.inviteInput = '';
    });
  }

  cancelInvite(): void {
    if (!window.confirm('Cancelar este convite?')) return;
    void this.mutate(() => this.post('couples/cancel'), 'Convite cancelado.', () => this.invitation.set(null));
  }

  savePrivacy(): void {
    void this.mutate(() => firstValueFrom(this.http.put('/api/couples/privacy', this.privacy, this.authHeaders())), 'Preferências de privacidade salvas.');
  }

  addLoanItem(): void {
    if (this.loanForm.items.length < 50) this.loanForm.items.push({ description: '', amount: null });
  }

  removeLoanItem(index: number): void {
    if (this.loanForm.items.length > 1) this.loanForm.items.splice(index, 1);
  }

  createLoan(): void {
    const f = this.loanForm;
    if (!f.description.trim() || !f.items.length || f.items.some(i => !i.description.trim() || !this.validAmount(i.amount))) return this.invalid('Informe a descrição e valores positivos para todos os itens.');
    void this.mutate(() => this.post('loans', { ...f, dueDate: f.dueDate || null }), 'Empréstimo enviado para confirmação.', () => {
      this.loanForm = { description: '', notes: '', dueDate: '', items: [{ description: '', amount: null }] };
      this.panel = '';
    });
  }

  loanAction(loan: Loan, action: 'confirm' | 'reject' | 'cancel'): void {
    const label = { confirm: 'Confirmar a dívida', reject: 'Rejeitar a dívida', cancel: 'Cancelar o empréstimo' }[action];
    if (!window.confirm(label + '?')) return;
    void this.mutate(() => this.post('loans/' + loan.id + '/' + action), 'Empréstimo atualizado.');
  }

  startEvent(loan: Loan, item: LoanItem, kind: 'repayment' | 'forgive'): void {
    this.eventForm = { loanId: loan.id, itemId: item.id, kind, amount: null, description: '', limit: item.outstandingAmount };
  }

  saveEvent(): void {
    const f = this.eventForm;
    if (!f || !this.validAmount(f.amount) || f.amount > f.limit) return this.invalid('Informe um valor positivo que não exceda o saldo do item.');
    if (!window.confirm(f.kind === 'forgive' ? 'Confirmar o perdão deste valor?' : 'Confirmar o recebimento deste valor?')) return;
    void this.mutate(() => this.post('loans/' + f.loanId + '/items/' + f.itemId + '/' + f.kind, {
      amount: f.amount, description: f.description
    }), f.kind === 'forgive' ? 'Perdão registrado.' : 'Devolução registrada.', () => this.eventForm = null);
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
    if ([1, 5, 7, 9].includes(type)) return '+';
    if ([2, 4, 6, 8].includes(type)) return '-';
    return '';
  }
}