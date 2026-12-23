.runs[]
| ([.tool.driver, .tool.extensions[]?] | map(.rules[]?) | INDEX(.id)) as $rules
| .results[]
| (.ruleId // .rule.id) as $id
| $rules[$id] as $rule
| (.level // $rule.defaultConfiguration.level // "warning") as $level
| ($rule.properties["security-severity"] // "0" | tonumber) as $severity
| select($level == "error" or $severity >= 7)
| .locations[0].physicalLocation as $place
| "\($place.artifactLocation.uri):\($place.region.startLine) \($id) (\($level), severity \($severity)): \(.message.text)"
