export interface AppShellState {
  readonly sidebarCollapsed: boolean;
  readonly sidebarPinned: boolean;
  readonly currentLanguage: string;
}

export interface HttpUiState {
  readonly pendingRequests: number;
}

export interface RootState {
  readonly appShell: AppShellState;
  readonly httpUi: HttpUiState;
}
