export default {
  accountId: "f177753cffe39d2658396eab4d83da74",
  worker: {
    name: "livedeck-update",
    entrypoint: "./src/index.ts",
    compatibilityDate: "2026-12-31",
    domains: ["update.tiaoyin.cc.cd"],
    observability: {
      enabled: true,
      logs: { enabled: true, headSamplingRate: 1 },
      traces: { enabled: true, headSamplingRate: 0.05 },
    },
  },
};
