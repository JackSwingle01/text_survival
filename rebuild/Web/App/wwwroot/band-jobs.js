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

/** A person's choice as the host's BandJobDto, or null for free: the job's kind and focus, and a build's recipe. */
export function bandJob(who, job, target) {
  if (!job) return null;
  const d = { who, kind: job.kind };
  if (job.focus) d.focus = job.focus;
  if (job.choices.length) d.recipe = target;
  return d;
}
