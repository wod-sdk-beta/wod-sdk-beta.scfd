import { shallowRef } from 'vue';
import { serverClockOffsetMs } from '../../kit/ServerClock';

/** Moves while a console is open and seen. @internal */
const moment = shallowRef(0);

/** The time now by the server's clock; a view that reads it is drawn again as time passes. */
export function consoleNow(): Date {
  void moment.value;
  return new Date(Date.now() + serverClockOffsetMs());
}

/** Draws again every view that reads the time. */
export function moveConsoleClock(): void {
  moment.value++;
}
