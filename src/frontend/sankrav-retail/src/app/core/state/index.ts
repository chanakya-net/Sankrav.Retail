import type { ActionReducerMap, MetaReducer } from '@ngrx/store';

import { appShellFeatureKey, appShellReducer } from './app-shell.reducer';
import { httpUiFeatureKey, httpUiReducer } from './http-ui.reducer';
import type { RootState } from './app.state';
import { scopeResetMetaReducer } from '../context/shop-context.actions';

export const rootReducers: ActionReducerMap<RootState> = {
  [appShellFeatureKey]: appShellReducer,
  [httpUiFeatureKey]: httpUiReducer,
};

export const metaReducers: MetaReducer<RootState>[] = [scopeResetMetaReducer];
