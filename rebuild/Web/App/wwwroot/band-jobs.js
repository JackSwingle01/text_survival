// The Tribe page's job menu, built from the jobs the host sends, which are the Sim's AskableJobs. The page keeps only
// "Free for the day", which is no job.

export const FREE = 'free';

/** The first menu's options: free for the day, then each job by its place in the host's list. */
export const jobMenu = (jobs) => [
  { id: FREE, label: 'Free for the day' },
  ...jobs.map((j, i) => ({ id: String(i), label: j.label })),
];

/** The job an option picks, or null for free. */
export const jobOf = (jobs, id) => (id === FREE ? null : (jobs[Number(id)] ?? null));

/** The first few jobs, the gathering ones, dealt round the band as each person's choice until the leader picks. */
export const dealtJob = (jobs, i) => String(i % Math.min(5, jobs.length));

/** The job a person holds, as a choice on the menu: its option, a build's recipe and the amount asked; null for none. */
export function heldChoice(jobs, held) {
  if (!held) return null;
  const i = jobs.findIndex((j) => j.id === held.job);
  return i < 0 ? null : { kind: String(i), target: held.recipe, amount: held.amount };
}

/** The amount a choice asks: the leader's, else the job's default; none for a job with no amount. */
export const amountOf = (job, amount) => (job?.unit ? (amount ?? job.amount) : undefined);

/** A person's choice as the host's BandJobDto, or null for free: the job's id, a build's recipe and the amount asked. */
export function bandJob(who, job, target, amount) {
  if (!job) return null;
  const d = { who, job: job.id };
  if (job.choices.length) d.recipe = target;
  const asked = amountOf(job, amount);
  if (asked !== undefined) d.amount = asked;
  return d;
}
