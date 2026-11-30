import type { NextConfig } from "next";

const config: NextConfig = {
  async rewrites() {
    const gateway = process.env.PAYBILL_GATEWAY_URL ?? "http://127.0.0.1:5100";
    return [{ source: "/api/paybill/:path*", destination: `${gateway}/:path*` }];
  },
};

export default config;
