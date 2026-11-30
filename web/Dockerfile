FROM node:26.13.1-bookworm-slim
WORKDIR /app
RUN chown node:node /app
USER node
COPY --chown=node:node web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY --chown=node:node web/ ./
ENV NEXT_TELEMETRY_DISABLED=1 PAYBILL_GATEWAY_URL=http://gateway:8080
RUN npm run build
EXPOSE 3000
CMD ["npm", "run", "start", "--", "--hostname", "0.0.0.0"]
