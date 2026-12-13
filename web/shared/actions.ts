export type Act = (run: () => Promise<unknown>, after?: () => void) => Promise<void>;
export type Say = (text: string, bad?: boolean) => void;
export type Fail = (error: unknown) => void;
