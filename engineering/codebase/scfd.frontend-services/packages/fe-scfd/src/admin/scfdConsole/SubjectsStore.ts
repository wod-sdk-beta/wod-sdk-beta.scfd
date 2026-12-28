import type { SubjectCalendarQuery, SubjectPostsQuery, SubjectSearchQuery } from '../../contracts';
import type { ConsoleClientRead } from './ConsoleClientRead';

/** Reads the subjects posts are about; the views keep what they read. */
export function createSubjectsStore(read: ConsoleClientRead) {
  return {
    /** Searches the pool's subjects. */
    searchSubjects: (query: SubjectSearchQuery, signal?: AbortSignal) =>
      read(signal, (api, reading) => api.subjects.search(query, reading)),
    /** Reads one subject of the pool with its occurrences by year. */
    readSubject: (subjectId: string, signal?: AbortSignal) =>
      read(signal, (api, reading) => api.subjects.get(subjectId, reading)),
    /** Reads one page of a subject's posts. */
    readSubjectPosts: (subjectId: string, query: SubjectPostsQuery, signal?: AbortSignal) =>
      read(signal, (api, reading) => api.subjects.posts(subjectId, query, reading)),
    /** Reads the pool's occurrences in a window. */
    readSubjectCalendar: (query: SubjectCalendarQuery, signal?: AbortSignal) =>
      read(signal, (api, reading) => api.subjects.calendar(query, reading)),
  };
}
