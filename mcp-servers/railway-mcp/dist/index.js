"use strict";
Object.defineProperty(exports, "__esModule", { value: true });
const index_js_1 = require("@modelcontextprotocol/sdk/server/index.js");
const stdio_js_1 = require("@modelcontextprotocol/sdk/server/stdio.js");
const types_js_1 = require("@modelcontextprotocol/sdk/types.js");
const RAILWAY_API = 'https://backboard.railway.app/graphql/v2';
const TOKEN = process.env.RAILWAY_TOKEN;
// ---------------------------------------------------------------------------
// GraphQL helper
// ---------------------------------------------------------------------------
async function gql(query, variables = {}) {
    if (!TOKEN)
        throw new Error('RAILWAY_TOKEN env var not set');
    const res = await fetch(RAILWAY_API, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
            Authorization: `Bearer ${TOKEN}`,
        },
        body: JSON.stringify({ query, variables }),
    });
    const json = (await res.json());
    if (json.errors?.length)
        throw new Error(json.errors.map(e => e.message).join('; '));
    return json.data;
}
// ---------------------------------------------------------------------------
// MCP server
// ---------------------------------------------------------------------------
const server = new index_js_1.Server({ name: 'railway-mcp', version: '1.0.0' }, { capabilities: { tools: {} } });
server.setRequestHandler(types_js_1.ListToolsRequestSchema, async () => ({
    tools: [
        {
            name: 'list_projects',
            description: 'List all Railway projects in your account',
            inputSchema: { type: 'object', properties: {} },
        },
        {
            name: 'get_project',
            description: 'Get full details of a Railway project: services, environments, domains',
            inputSchema: {
                type: 'object',
                properties: {
                    projectId: { type: 'string', description: 'Railway project ID' },
                },
                required: ['projectId'],
            },
        },
        {
            name: 'list_deployments',
            description: 'List recent deployments for a service',
            inputSchema: {
                type: 'object',
                properties: {
                    projectId: { type: 'string', description: 'Railway project ID' },
                    serviceId: { type: 'string', description: 'Service ID (optional — omit for all services)' },
                    environmentId: { type: 'string', description: 'Environment ID (optional)' },
                },
                required: ['projectId'],
            },
        },
        {
            name: 'get_deployment_logs',
            description: 'Get logs for a specific deployment',
            inputSchema: {
                type: 'object',
                properties: {
                    deploymentId: { type: 'string', description: 'Deployment ID' },
                },
                required: ['deploymentId'],
            },
        },
        {
            name: 'trigger_deploy',
            description: 'Trigger a new deployment for a service (re-deploy latest)',
            inputSchema: {
                type: 'object',
                properties: {
                    serviceId: { type: 'string', description: 'Service ID' },
                    environmentId: { type: 'string', description: 'Environment ID' },
                },
                required: ['serviceId', 'environmentId'],
            },
        },
        {
            name: 'list_variables',
            description: 'List all environment variables for a service in an environment',
            inputSchema: {
                type: 'object',
                properties: {
                    projectId: { type: 'string', description: 'Railway project ID' },
                    environmentId: { type: 'string', description: 'Environment ID' },
                    serviceId: { type: 'string', description: 'Service ID (optional)' },
                },
                required: ['projectId', 'environmentId'],
            },
        },
        {
            name: 'set_variable',
            description: 'Set (upsert) an environment variable for a service',
            inputSchema: {
                type: 'object',
                properties: {
                    projectId: { type: 'string', description: 'Railway project ID' },
                    environmentId: { type: 'string', description: 'Environment ID' },
                    serviceId: { type: 'string', description: 'Service ID' },
                    name: { type: 'string', description: 'Variable name' },
                    value: { type: 'string', description: 'Variable value' },
                },
                required: ['projectId', 'environmentId', 'serviceId', 'name', 'value'],
            },
        },
        {
            name: 'delete_variable',
            description: 'Delete an environment variable from a service',
            inputSchema: {
                type: 'object',
                properties: {
                    projectId: { type: 'string', description: 'Railway project ID' },
                    environmentId: { type: 'string', description: 'Environment ID' },
                    serviceId: { type: 'string', description: 'Service ID' },
                    name: { type: 'string', description: 'Variable name to delete' },
                },
                required: ['projectId', 'environmentId', 'serviceId', 'name'],
            },
        },
        {
            name: 'get_service_domains',
            description: 'Get all domains (Railway-generated + custom) for a service',
            inputSchema: {
                type: 'object',
                properties: {
                    projectId: { type: 'string', description: 'Railway project ID' },
                    serviceId: { type: 'string', description: 'Service ID' },
                    environmentId: { type: 'string', description: 'Environment ID' },
                },
                required: ['projectId', 'serviceId', 'environmentId'],
            },
        },
        {
            name: 'whoami',
            description: 'Get the currently authenticated Railway account info',
            inputSchema: { type: 'object', properties: {} },
        },
    ],
}));
server.setRequestHandler(types_js_1.CallToolRequestSchema, async (req) => {
    const { name, arguments: args } = req.params;
    const a = (args ?? {});
    try {
        switch (name) {
            // -----------------------------------------------------------------------
            case 'whoami': {
                const data = await gql(`
          query { me { id name email registrationStatus } }
        `);
                return { content: [{ type: 'text', text: JSON.stringify(data.me, null, 2) }] };
            }
            // -----------------------------------------------------------------------
            case 'list_projects': {
                const data = await gql(`
          query {
            projects {
              edges {
                node {
                  id name description createdAt updatedAt
                  services { edges { node { id name } } }
                  environments { edges { node { id name } } }
                }
              }
            }
          }
        `);
                const projects = data.projects.edges.map(e => e.node);
                return { content: [{ type: 'text', text: JSON.stringify(projects, null, 2) }] };
            }
            // -----------------------------------------------------------------------
            case 'get_project': {
                const data = await gql(`
          query($id: String!) {
            project(id: $id) {
              id name description createdAt updatedAt
              services {
                edges {
                  node {
                    id name
                    serviceInstances {
                      edges {
                        node {
                          id
                          domains {
                            serviceDomains { domain }
                            customDomains { domain }
                          }
                        }
                      }
                    }
                  }
                }
              }
              environments { edges { node { id name } } }
            }
          }
        `, { id: a.projectId });
                return { content: [{ type: 'text', text: JSON.stringify(data.project, null, 2) }] };
            }
            // -----------------------------------------------------------------------
            case 'list_deployments': {
                const input = { projectId: a.projectId };
                if (a.serviceId)
                    input.serviceId = a.serviceId;
                if (a.environmentId)
                    input.environmentId = a.environmentId;
                const data = await gql(`
          query($input: DeploymentListInput!) {
            deployments(first: 20, input: $input) {
              edges {
                node {
                  id status createdAt updatedAt
                  url staticUrl
                  service { id name }
                  environment { id name }
                }
              }
            }
          }
        `, { input });
                const deployments = data.deployments.edges.map(e => e.node);
                return { content: [{ type: 'text', text: JSON.stringify(deployments, null, 2) }] };
            }
            // -----------------------------------------------------------------------
            case 'get_deployment_logs': {
                const data = await gql(`
          query($deploymentId: String!) {
            deploymentLogs(deploymentId: $deploymentId) {
              message timestamp severity
            }
          }
        `, { deploymentId: a.deploymentId });
                const logs = (data.deploymentLogs ?? [])
                    .map((l) => `[${l.timestamp}] ${l.severity}: ${l.message}`)
                    .join('\n');
                return { content: [{ type: 'text', text: logs || 'No logs found.' }] };
            }
            // -----------------------------------------------------------------------
            case 'trigger_deploy': {
                const data = await gql(`
          mutation($serviceId: String!, $environmentId: String!) {
            serviceInstanceDeploy(serviceId: $serviceId, environmentId: $environmentId)
          }
        `, { serviceId: a.serviceId, environmentId: a.environmentId });
                return {
                    content: [{
                            type: 'text',
                            text: data.serviceInstanceDeploy
                                ? 'Deployment triggered successfully.'
                                : 'Deployment trigger returned false — check Railway dashboard.',
                        }],
                };
            }
            // -----------------------------------------------------------------------
            case 'list_variables': {
                const vars = {
                    projectId: a.projectId,
                    environmentId: a.environmentId,
                };
                if (a.serviceId)
                    vars.serviceId = a.serviceId;
                const data = await gql(`
          query($projectId: String!, $environmentId: String!, $serviceId: String) {
            variables(projectId: $projectId, environmentId: $environmentId, serviceId: $serviceId)
          }
        `, vars);
                return { content: [{ type: 'text', text: JSON.stringify(data.variables, null, 2) }] };
            }
            // -----------------------------------------------------------------------
            case 'set_variable': {
                await gql(`
          mutation($input: VariableUpsertInput!) {
            variableUpsert(input: $input)
          }
        `, {
                    input: {
                        projectId: a.projectId,
                        environmentId: a.environmentId,
                        serviceId: a.serviceId,
                        name: a.name,
                        value: a.value,
                    },
                });
                return { content: [{ type: 'text', text: `Variable "${a.name}" set successfully.` }] };
            }
            // -----------------------------------------------------------------------
            case 'delete_variable': {
                await gql(`
          mutation($input: VariableDeleteInput!) {
            variableDelete(input: $input)
          }
        `, {
                    input: {
                        projectId: a.projectId,
                        environmentId: a.environmentId,
                        serviceId: a.serviceId,
                        name: a.name,
                    },
                });
                return { content: [{ type: 'text', text: `Variable "${a.name}" deleted.` }] };
            }
            // -----------------------------------------------------------------------
            case 'get_service_domains': {
                const data = await gql(`
          query($id: String!) {
            project(id: $id) {
              services {
                edges {
                  node {
                    id name
                    serviceInstances {
                      edges {
                        node {
                          domains {
                            serviceDomains { domain }
                            customDomains { domain }
                          }
                        }
                      }
                    }
                  }
                }
              }
            }
          }
        `, { id: a.projectId });
                const services = data.project?.services?.edges ?? [];
                const service = services.find((e) => e.node.id === a.serviceId);
                if (!service)
                    return { content: [{ type: 'text', text: 'Service not found in project.' }] };
                const instances = service.node.serviceInstances?.edges ?? [];
                const domains = instances.flatMap((e) => {
                    const d = e.node.domains ?? {};
                    return [
                        ...(d.serviceDomains ?? []).map((x) => ({ type: 'railway', domain: x.domain })),
                        ...(d.customDomains ?? []).map((x) => ({ type: 'custom', domain: x.domain })),
                    ];
                });
                return { content: [{ type: 'text', text: JSON.stringify(domains, null, 2) }] };
            }
            default:
                return { content: [{ type: 'text', text: `Unknown tool: ${name}` }], isError: true };
        }
    }
    catch (err) {
        const message = err instanceof Error ? err.message : String(err);
        return { content: [{ type: 'text', text: `Error: ${message}` }], isError: true };
    }
});
async function main() {
    const transport = new stdio_js_1.StdioServerTransport();
    await server.connect(transport);
    console.error('[Railway MCP] Server running');
}
main().catch(console.error);
