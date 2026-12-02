FROM node:24-alpine AS validation
WORKDIR /app
COPY --chown=node:node server.mjs catalog.test.mjs http.test.mjs ./
COPY --chown=node:node public ./public
USER node
RUN node --test catalog.test.mjs http.test.mjs
FROM node:24-alpine
WORKDIR /app
COPY --from=validation --chown=node:node /app/server.mjs ./
COPY --from=validation --chown=node:node /app/public ./public
USER node
ENV PORT=8080 NODE_ENV=production
EXPOSE 8080
CMD ["node","server.mjs"]
