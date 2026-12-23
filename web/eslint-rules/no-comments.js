export const noComments = {
  meta: {
    type: 'problem',
    docs: { description: 'Disallow comments. Reasons for decisions belong in docs/adr.' },
    messages: { comment: 'Remove the comment.' },
    schema: [],
  },
  create(context) {
    const report = () => {
      const { sourceCode } = context;
      const comments = sourceCode.comments ?? sourceCode.getAllComments();
      for (const comment of comments) {
        context.report({ loc: sourceCode.getLoc(comment), messageId: 'comment' });
      }
    };
    return { Program: report, StyleSheet: report };
  },
};
