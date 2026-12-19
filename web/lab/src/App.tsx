import { working } from '@shared/api';
import { Frame, Loading } from '@shared/Frame';
import { useTakeKeys } from '@shared/keys';
import { useServer } from '@shared/useServer';
import type { State } from './api';
import { CloneView } from './views/CloneView';

const isBusy = (state: State) => state.rounds.some(working);

export function App() {
  const { state, notice, say, act } = useServer<State>(isBusy);
  useTakeKeys();
  return (
    <Frame name="Voice Lab" notice={notice}>
      {state ? <CloneView state={state} act={act} say={say} /> : <Loading />}
    </Frame>
  );
}
