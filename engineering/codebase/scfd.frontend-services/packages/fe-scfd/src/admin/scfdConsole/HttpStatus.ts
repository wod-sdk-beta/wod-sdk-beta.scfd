/** Defines the HTTP statuses the console reads. */
export const HttpStatus = {
  /** Refers to the unauthorized status (401). */
  Unauthorized: 401,
  /** Refers to the forbidden status (403). */
  Forbidden: 403,
  /** Refers to the not found status (404). */
  NotFound: 404,
  /** Refers to the internal server error status (500). */
  InternalServerError: 500,
} as const;
