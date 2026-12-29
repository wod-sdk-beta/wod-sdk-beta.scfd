import {
  CircleAlert,
  CircleCheck,
  CircleMinus,
  CirclePause,
  Clock,
  LoaderCircle,
  type LucideIcon,
} from 'lucide-vue-next';
import { FlowNodeState } from './FlowNodeState';

/** Each state's mark, which says it without its colour; a planned node wears none. */
export const FlowNodeMarks = {
  [FlowNodeState.Pending]: Clock,
  [FlowNodeState.Running]: LoaderCircle,
  [FlowNodeState.Completed]: CircleCheck,
  [FlowNodeState.Failed]: CircleAlert,
  [FlowNodeState.Skipped]: CircleMinus,
  [FlowNodeState.Interrupted]: CirclePause,
} as const satisfies Partial<Record<FlowNodeState, LucideIcon>>;
