-- Standing rows for RollbackWalkTests, in the shape 108 left the schema: one or more in every table that no migration fills.
-- Never add to them for a later migration; give it its own seed file, applied after it.
INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id) VALUES
('10000000-0000-7000-8000-000000000001','olx_uz','OLX','A publisher.','2026-11-01Z','2026-11-02Z','1f000000-0000-7000-8000-000000000001'),
('10000000-0000-7000-8000-000000000002','afisha','Afisha','Another publisher.','2026-11-01Z','2026-11-02Z','1f000000-0000-7000-8000-000000000002');

INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,created_at,updated_at) VALUES
('20000000-0000-7000-8000-000000000001','olx_uz_website','OLX Uzbekistan','10000000-0000-7000-8000-000000000001','olx_uz','other','https://www.olx.uz/','page','2026-11-01Z','2026-11-02Z'),
('20000000-0000-7000-8000-000000000002','afisha_uz_website','Afisha','10000000-0000-7000-8000-000000000002','afisha','other','https://www.afisha.uz/','sitemap','2026-11-01Z','2026-11-02Z');

INSERT INTO scfd.content_source_categories(id,content_source_id,content_source_key,external_key,route,created_at,updated_at) VALUES
('21000000-0000-7000-8000-000000000001','20000000-0000-7000-8000-000000000001','olx_uz_website','real_estate','/nedvizhimost/','2026-11-01Z','2026-11-02Z'),
('21000000-0000-7000-8000-000000000002','20000000-0000-7000-8000-000000000001','olx_uz_website','transport','/transport/','2026-11-01Z','2026-11-02Z');

INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_at,updated_by) VALUES('olx_uz',true,'2026-11-01Z','operator');

INSERT INTO scfd.content_source_settings(id,content_source_id,robots_policy_type,retention_class,capability_policy,status,state_since,created_at,updated_at,model_processing_mode_type,catalog_key) VALUES
('22000000-0000-7000-8000-000000000001','20000000-0000-7000-8000-000000000001','obey','standard','{"allow":["page"]}','active','2026-11-01Z','2026-11-01Z','2026-11-02Z','auto','olx_uz'),
('22000000-0000-7000-8000-000000000002','20000000-0000-7000-8000-000000000002','ignore','intake','{}','paused','2026-11-01Z','2026-11-01Z','2026-11-02Z','manual',NULL);

INSERT INTO scfd.pipelines(id,content_source_id,scope_key,scope,name,status,pause_reason_type,state_since,is_pinned,ai_mode_type,limits,step_overrides,created_by,created_at,auto_off_after,failures_since,auto_off_at,auto_off_run_id,auto_off_failures,auto_off_reason,target_key,plan) VALUES
('30000000-0000-7000-8000-000000000001','20000000-0000-7000-8000-000000000001','https://www.olx.uz/flats','{"url":"https://www.olx.uz/flats"}','Flats','active',NULL,'2026-11-01Z',true,'full','{"maxPages":5}','{"capture":{"route":"static"}}','operator','2026-11-01Z',3,'2026-11-03Z','2026-11-04Z',gen_random_uuid(),3,'three failed runs','flats','{"key":"flats","name":"Flats"}'),
('30000000-0000-7000-8000-000000000002','20000000-0000-7000-8000-000000000002','events','{"url":"https://www.afisha.uz/events"}','Events','paused','operator','2026-11-01Z',false,'off','{}','{}',NULL,'2026-11-01Z',NULL,NULL,NULL,NULL,NULL,NULL,NULL,NULL);

INSERT INTO scfd.schedules(id,pipeline_id,type,mode_type,every_interval,max_interval,cron,time_zone,window_start,window_end,is_enabled,next_due_at,last_queued_at,created_at,stage_options,turned_off_at) VALUES
('31000000-0000-7000-8000-000000000001','30000000-0000-7000-8000-000000000001','capture','adaptive','1 hour','6 hours',NULL,'Asia/Tashkent','08:00','22:00',true,'2026-11-05Z','2026-11-04Z','2026-11-01Z','{"batchSize":5}',NULL),
('31000000-0000-7000-8000-000000000002','30000000-0000-7000-8000-000000000002','post_preview_capture','cron',NULL,NULL,'0 6 * * *','Asia/Tashkent',NULL,NULL,false,NULL,'2026-11-04Z','2026-11-01Z',NULL,'2026-11-04Z'),
('31000000-0000-7000-8000-000000000003','30000000-0000-7000-8000-000000000001','check','interval','2 hours',NULL,NULL,'Asia/Tashkent',NULL,NULL,true,'2026-11-05Z',NULL,'2026-11-01Z',NULL,NULL);

INSERT INTO scfd.runs(id,pipeline_id,schedule_id,type,trigger_type,scheduled_for,frozen,status,stage,steps,pages,discovered,captured,unchanged,failed,gone,skipped,requests,bytes,cost_usd_est,cost_usd_billed,is_enumeration_complete,lease_owner,lease_until,heartbeat_at,revision,is_cancellation_requested,errors,completion_reason_type,fetch_outcome_type,message,queued_at,started_at,finished_at,new_posts) VALUES
('32000000-0000-7000-8000-000000000001','30000000-0000-7000-8000-000000000001','31000000-0000-7000-8000-000000000001','capture','schedule','2026-11-04Z','{"limits":{"maxPages":5}}','completed','capture','[{"step":"capture","count":2}]',1,2,3,4,5,6,7,8,9,0.5,0.25,true,NULL,NULL,'2026-11-04Z',2,true,'[{"reason":"timeout","count":1}]','limit_reached','rate_limited','done','2026-11-04Z','2026-11-04T01:00Z','2026-11-04T02:00Z',2),
('32000000-0000-7000-8000-000000000002','30000000-0000-7000-8000-000000000002',NULL,'post_preview_capture','manual','2026-11-04Z','{"stage":{"batchSize":5}}','queued',NULL,'[]',0,0,0,0,0,0,0,0,0,0,NULL,false,NULL,NULL,NULL,0,false,'[]',NULL,NULL,NULL,'2026-11-04Z',NULL,NULL,NULL),
('32000000-0000-7000-8000-000000000003','30000000-0000-7000-8000-000000000001','31000000-0000-7000-8000-000000000003','check','schedule','2026-11-04Z','{}','running',NULL,'[]',0,0,0,0,0,0,0,0,0,0,NULL,false,'worker-1','2026-11-05Z','2026-11-04Z',1,false,'[]',NULL,NULL,NULL,'2026-11-04Z','2026-11-04Z',NULL,NULL);

INSERT INTO scfd.posts(id,kind,status,state_since,is_verifiable,relisted_at,relist_count,alias_of,merged_into,purged_at,primary_locale,published_at,base,field_prov,dedup_state,revision,first_seen_at,last_updated_at) VALUES
('40000000-0000-7000-8000-000000000001','listing','live','2026-11-01Z',true,'2026-11-02Z',1,NULL,NULL,NULL,'ru','2026-11-01Z','{"title":"Flat","schema":"wod.post.v1","type":"listing","extras":{"listing":{"schema":"wod.listing.v1","price":{"amount":100,"currency":"USD"}}}}','{"title":{"tierLevel":"rules"}}','settled',2,'2026-11-01Z','2026-11-03Z'),
('40000000-0000-7000-8000-000000000002','listing','gone','2026-11-01Z',false,NULL,0,'40000000-0000-7000-8000-000000000001','40000000-0000-7000-8000-000000000001','2026-11-04Z','uz',NULL,'{"title":"Flat again"}','{}','pending',1,'2026-11-01Z','2026-11-03Z'),
('40000000-0000-7000-8000-000000000003','event','suspect','2026-11-01Z',true,NULL,0,NULL,NULL,NULL,'ru','2026-11-02Z','{"title":"Show"}','{}','settled',1,'2026-11-01Z','2026-11-03Z');

INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,origin_key,role_type,parent_link_id,locale,status,state_since,retired_at,retired_reason,check_capability,consent_id,first_seen_at,last_updated_at,gone_at,relist_count,latest_capture_id,latest_captured_at,latest_content_hash) VALUES
('41000000-0000-7000-8000-000000000001','20000000-0000-7000-8000-000000000001','40000000-0000-7000-8000-000000000001','a1','https://www.olx.uz/a1',decode(repeat('a1',16),'hex'),'origin-a1','primary',NULL,'ru','live','2026-11-01Z',NULL,NULL,'full',gen_random_uuid(),'2026-11-01Z','2026-11-03Z',NULL,1,gen_random_uuid(),'2026-11-03Z',decode(repeat('01',32),'hex')),
('41000000-0000-7000-8000-000000000002','20000000-0000-7000-8000-000000000001','40000000-0000-7000-8000-000000000002','a2','https://www.olx.uz/a2',decode(repeat('a2',16),'hex'),NULL,'copy','41000000-0000-7000-8000-000000000001','uz','gone','2026-11-02Z','2026-11-03Z','merged_duplicate','none',NULL,'2026-11-01Z','2026-11-03Z','2026-11-03Z',0,NULL,NULL,NULL),
('41000000-0000-7000-8000-000000000003','20000000-0000-7000-8000-000000000002','40000000-0000-7000-8000-000000000003','e1','https://www.afisha.uz/e1',decode(repeat('e1',16),'hex'),NULL,'primary',NULL,'ru','suspect','2026-11-02Z',NULL,NULL,'weak',NULL,'2026-11-01Z','2026-11-03Z',NULL,0,NULL,NULL,NULL);

INSERT INTO scfd.post_texts(post_id,locale,title,body,match_text,text_norm_hash,num_sig,link_id,updated_at) VALUES
('40000000-0000-7000-8000-000000000001','ru','Flat','Two rooms.','flat two rooms',decode(repeat('02',16),'hex'),decode(repeat('03',16),'hex'),'41000000-0000-7000-8000-000000000001','2026-11-03Z'),
('40000000-0000-7000-8000-000000000003','ru','Show','An evening.','show',NULL,NULL,'41000000-0000-7000-8000-000000000003','2026-11-03Z');

INSERT INTO scfd.post_revisions(post_id,revision,at,updated_fields,content_hash,prices_hash) VALUES
('40000000-0000-7000-8000-000000000001',1,'2026-11-01Z','{title}',decode(repeat('04',32),'hex'),decode(repeat('05',32),'hex')),
('40000000-0000-7000-8000-000000000001',2,'2026-11-03Z','{price}',decode(repeat('06',32),'hex'),NULL);

INSERT INTO scfd.post_tags(post_id,content_hash,revision,prompt_version,prompt_hash,inference_id,model,subject_type,domains,topics,about,timeframe_type,items,language,confidence,title_en,flags,status,error,created_at) VALUES
('40000000-0000-7000-8000-000000000001',decode(repeat('04',32),'hex'),2,1,'p1',gen_random_uuid(),'example/model','listing','["real-estate"]','{flats}','A flat.','ongoing',1,'ru',0.9,'Flat','["price"]','done',NULL,'2026-11-03Z'),
('40000000-0000-7000-8000-000000000003',decode(repeat('07',32),'hex'),1,NULL,NULL,NULL,NULL,NULL,'[]','{}',NULL,NULL,NULL,NULL,NULL,NULL,'[]','failed','model_unavailable','2026-11-03Z');

INSERT INTO scfd.post_extractions(post_id,content_hash,use_case,revision,prompt_version,prompt_hash,inference_id,model,role,answer,flags,status,error,attempts,created_at,updated_at) VALUES
('40000000-0000-7000-8000-000000000001',decode(repeat('04',32),'hex'),'extract-listing',2,1,'p1',gen_random_uuid(),'example/model','announcement','{"offerType":"sale"}','["price"]','done',NULL,1,'2026-11-03Z','2026-11-03Z'),
('40000000-0000-7000-8000-000000000003',decode(repeat('07',32),'hex'),'extract-event',1,NULL,NULL,NULL,NULL,NULL,NULL,'[]','failed','model_unavailable',2,'2026-11-03Z','2026-11-03Z');

INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,attempts,lease_owner,lease_until,last_error,run_id,is_explicit) VALUES
('40000000-0000-7000-8000-000000000001','post-tags',decode(repeat('04',32),'hex'),'2026-11-03Z','2026-11-03Z',1,'worker-1','2026-11-05Z','timeout',NULL,true),
('40000000-0000-7000-8000-000000000001','extract-listing',decode(repeat('04',32),'hex'),'2026-11-03Z','2026-11-03Z',0,NULL,NULL,NULL,NULL,false),
('40000000-0000-7000-8000-000000000003','subject-resolve',decode(repeat('07',32),'hex'),'2026-11-03Z','2026-11-03Z',0,NULL,NULL,NULL,NULL,false);

INSERT INTO scfd.post_merges(id,survivor_id,loser_id,link_ids,created_at,undone_at) VALUES
(gen_random_uuid(),'40000000-0000-7000-8000-000000000001','40000000-0000-7000-8000-000000000002','{41000000-0000-7000-8000-000000000002}','2026-11-03Z',NULL);
INSERT INTO scfd.post_keep_apart(left_post_id,right_post_id,created_at) VALUES('40000000-0000-7000-8000-000000000001','40000000-0000-7000-8000-000000000003','2026-11-03Z');
INSERT INTO scfd.post_duplicates(link_id,reference_link_id,match,similarity,matched_at) VALUES('41000000-0000-7000-8000-000000000002','41000000-0000-7000-8000-000000000001','similar',0.75,'2026-11-03Z');
INSERT INTO scfd.post_link_pipelines(link_id,pipeline_id,first_seen_at,is_imported) VALUES
('41000000-0000-7000-8000-000000000001','30000000-0000-7000-8000-000000000001','2026-11-01Z',false),
('41000000-0000-7000-8000-000000000003','30000000-0000-7000-8000-000000000002','2026-11-01Z',true);

INSERT INTO scfd.captures(id,content_source_id,link_id,run_id,captured_at,request_url,final_url,outcome,http_status,route,provider,is_logged_out,terms_version,raw_hash,content_hash,body_ref,body_bytes,content_type,retention_class,expires_at,scrubbed_at,scrub_reason,warnings,body_inline) VALUES
('50000000-0000-7000-8000-000000000001','20000000-0000-7000-8000-000000000001','41000000-0000-7000-8000-000000000001','32000000-0000-7000-8000-000000000001','2026-11-03Z','https://www.olx.uz/a1','https://www.olx.uz/a1','ok',200,'static','direct',true,'1',decode(repeat('01',32),'hex'),decode(repeat('01',32),'hex'),'captures/a1',4,'text/html','standard','2027-01-02Z',NULL,NULL,'["short_body"]','\x74657874');

INSERT INTO scfd.link_readings(link_id,capture_id,captured_at,extractor_version,locale,title,body,fields,tier_map,contacts,updated_at) VALUES
('41000000-0000-7000-8000-000000000001','50000000-0000-7000-8000-000000000001','2026-11-03Z','olx@1','ru','Flat','Two rooms.','{"price":100}','{"price":"rules"}','{"phones":["+998000000000"]}','2026-11-03Z');
INSERT INTO scfd.link_schedule(link_id,next_check_at,last_checked_at,last_seen_at,last_enumerated_at,check_level,check_count,fail_count,consecutive_missing,last_outcome,is_due,last_read_at) VALUES
('41000000-0000-7000-8000-000000000001','2026-11-06Z','2026-11-03Z','2026-11-03Z','2026-11-03Z',2,3,1,1,'present',true,'2026-11-03Z');
INSERT INTO scfd.link_check_log(id,link_id,checked_at,method,outcome,http_status,run_id,work_item_id,evidence) VALUES
(gen_random_uuid(),'41000000-0000-7000-8000-000000000001','2026-11-03Z','direct_fetch','Present',200,'32000000-0000-7000-8000-000000000003',gen_random_uuid(),'{"note":"seen"}');
INSERT INTO scfd.link_events(id,link_id,at,from_state,to_state,reason,evidence,run_id,actor) VALUES
(gen_random_uuid(),'41000000-0000-7000-8000-000000000002','2026-11-03Z','live','gone','direct_404','{"status":404}','32000000-0000-7000-8000-000000000003','operator');

INSERT INTO scfd.processing_results(capture_id,processor,link_id,run_id,next_ready_at,processed_at,result) VALUES
('50000000-0000-7000-8000-000000000001','saved_reading','41000000-0000-7000-8000-000000000001','32000000-0000-7000-8000-000000000001','2026-11-03Z','2026-11-03Z','{"isSaved":true}');
INSERT INTO scfd.processing_runs(id,use_cases,scope,content_source_ids,post_ids,since,prompt_before,counts,requested_by,created_at) VALUES
(gen_random_uuid(),'{post-tags}','sources','{20000000-0000-7000-8000-000000000001}','{40000000-0000-7000-8000-000000000001}','2026-11-01Z',2,'{"queued":1}','operator','2026-11-03Z');

INSERT INTO scfd.discoveries(id,content_source_id,external_key,url,title,published_at,source_modified_at,native_fields,first_seen_at,last_seen_at,detail_state,next_detail_at,revision,link_id,reserved_run_id,detail_attempts,refused_at) VALUES
('60000000-0000-7000-8000-000000000001','20000000-0000-7000-8000-000000000001','a1','https://www.olx.uz/a1','Flat','2026-11-01Z','2026-11-02Z','{"views":1}','2026-11-01Z','2026-11-03Z','captured','2026-11-04Z',2,'41000000-0000-7000-8000-000000000001',NULL,1,NULL),
('60000000-0000-7000-8000-000000000002','20000000-0000-7000-8000-000000000001','a9','https://www.olx.uz/a9',NULL,NULL,NULL,NULL,'2026-11-01Z','2026-11-03Z','failed','2026-11-04Z',1,NULL,'32000000-0000-7000-8000-000000000001',5,'2026-11-03Z');
INSERT INTO scfd.discovery_scopes(pipeline_id,discovery_id,catalog_url,last_seen_at,first_seen_at) VALUES
('30000000-0000-7000-8000-000000000001','60000000-0000-7000-8000-000000000001','https://www.olx.uz/flats','2026-11-03Z','2026-11-01Z'),
('30000000-0000-7000-8000-000000000001','60000000-0000-7000-8000-000000000002','https://www.olx.uz/flats','2026-11-03Z','2026-11-01Z');
INSERT INTO scfd.enumerations(id,content_source_id,run_id,kind,started_at,finished_at,is_complete,item_count,previous_count,is_guard_tripped) VALUES
(gen_random_uuid(),'20000000-0000-7000-8000-000000000001','32000000-0000-7000-8000-000000000001','page','2026-11-04Z','2026-11-04Z',true,2,3,true);
INSERT INTO scfd.catalog_pages(pipeline_id,target_key,target,payload,entry_url,queued_at,completed_at) VALUES
('30000000-0000-7000-8000-000000000001','page-2','https://www.olx.uz/flats?page=2','{"page":2}','https://www.olx.uz/flats','2026-11-04Z','2026-11-04Z');

INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,bucket_key,step,lane,plan_ref,route,target,payload,state,priority,due_at,not_before,attempts,lease_owner,lease_until,outcome,last_error,created_at,finished_at) VALUES
('70000000-0000-7000-8000-000000000001','32000000-0000-7000-8000-000000000001','30000000-0000-7000-8000-000000000001','www.olx.uz','b1','capture','static','{"plan":"olx"}','static','https://www.olx.uz/a1','{"linkId":"41000000-0000-7000-8000-000000000001"}','done',2,'2026-11-04Z','2026-11-04Z',1,NULL,NULL,'captured','none','2026-11-04Z','2026-11-04Z'),
('70000000-0000-7000-8000-000000000002','32000000-0000-7000-8000-000000000002','30000000-0000-7000-8000-000000000002','www.afisha.uz',NULL,'post_preview_capture','static','{}',NULL,'https://www.afisha.uz/events',NULL,'queued',1,'2026-11-04Z','2026-11-04Z',0,NULL,NULL,NULL,NULL,'2026-11-04Z',NULL);
INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at,finished_at,outcome,message,retry_at,http_status,discovered,operations) VALUES
('32000000-0000-7000-8000-000000000001','70000000-0000-7000-8000-000000000001',1,'2026-11-04Z','2026-11-04Z','captured','ok','2026-11-05Z',200,1,'[{"name":"fetch"}]');
INSERT INTO scfd.resource_usage(id,at,run_id,work_item_id,pipeline_id,tenant_id,subscription_id,provider_account,host_key,lane,resource,units,usd_estimated,usd_billed,source) VALUES
(gen_random_uuid(),'2026-11-04Z','32000000-0000-7000-8000-000000000001','70000000-0000-7000-8000-000000000001','30000000-0000-7000-8000-000000000001',NULL,NULL,'account','www.olx.uz','static','requests',3,0.5,0.25,'estimate');

INSERT INTO scfd.fetch_validators(url,etag,last_modified,body,content_type,updated_at) VALUES('https://www.olx.uz/flats','"v1"','2026-11-03Z','\x74657874','text/html','2026-11-03Z');
INSERT INTO scfd.host_state(host_key,max_concurrency,min_delay_ms,adaptive_delay_ms,crawl_delay_s,retry_after_until,paused_until,pause_reason,consecutive_failures,next_allowed_at,in_flight,window_start,window_end,window_time_zone,updated_at,robots) VALUES
('www.olx.uz',2,500,100,3,'2026-11-05Z','2026-11-05Z','rate_limited',2,'2026-11-04Z',0,'08:00','22:00','Asia/Tashkent','2026-11-04Z','{"https://www.olx.uz":{"status":200}}');
INSERT INTO scfd.host_lane(host_key,lane,consecutive_failures,last_challenge_type,paused_until,success_ewma,max_concurrency,in_flight,updated_at,recovered_at) VALUES
('www.olx.uz','static',2,'captcha','2026-11-05Z',0.5,2,0,'2026-11-04Z','2026-11-03Z');
INSERT INTO scfd.host_policies(host_key,content_signals_mode,content_signals,note,updated_at) VALUES('www.olx.uz','enforce','{"search":"yes"}','A note.','2026-11-03Z');

INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,file_id,retry_at,bytes,outcome,finished_at) VALUES
(gen_random_uuid(),'20000000-0000-7000-8000-000000000001','favicon','https://www.olx.uz/favicon.ico',gen_random_uuid(),'2026-11-05Z',64,'stored','2026-11-03Z'),
(gen_random_uuid(),'20000000-0000-7000-8000-000000000001','image','https://www.olx.uz/a1.jpg',NULL,'2026-11-05Z',NULL,NULL,NULL);

INSERT INTO scfd.subjects(id,subject_type,name,name_key,aliases,alias_keys,primary_domain,facts,status,cadence_type,cadence_confidence,first_seen_at,last_seen_at,merged_into,created_at,updated_at) VALUES
('80000000-0000-7000-8000-000000000001','listing','Flat','flat','{Apartment}','{apartment}','real-estate','{"offerType":"sale","location":{"cityKey":"tashkent"}}','sold','unknown',0,'2026-11-01Z','2026-11-03Z',NULL,'2026-11-01Z','2026-11-03Z'),
('80000000-0000-7000-8000-000000000002','event','Show','show','{}','{}','entertainment','{}','active','annual',0.5,'2026-11-01Z','2026-11-03Z',NULL,'2026-11-01Z','2026-11-03Z'),
('80000000-0000-7000-8000-000000000003','event','Show again','show again','{}','{}',NULL,'{}','active','unknown',0,'2026-11-01Z','2026-11-03Z','80000000-0000-7000-8000-000000000002','2026-11-01Z','2026-11-03Z');
INSERT INTO scfd.subject_occurrences(id,subject_id,label,starts,ends,precision_level,certainty_type,is_predicted,status,place,history,created_at,updated_at) VALUES
('81000000-0000-7000-8000-000000000001','80000000-0000-7000-8000-000000000002','2026','2026-12-01','2026-12-02','day','stated',false,'scheduled','{"cityKey":"tashkent"}','[{"status":"scheduled"}]','2026-11-01Z','2026-11-03Z');
INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,occurrence_id,role_type,updates,offer,confidence,created_at,updated_at) VALUES
('40000000-0000-7000-8000-000000000001','80000000-0000-7000-8000-000000000001',decode(repeat('04',32),'hex'),'extract-listing',NULL,'announcement','{}','{"contentSourceId":"20000000-0000-7000-8000-000000000001","externalKey":"a1","authorKey":"author-1"}',0.9,'2026-11-03Z','2026-11-03Z'),
('40000000-0000-7000-8000-000000000003','80000000-0000-7000-8000-000000000002',decode(repeat('07',32),'hex'),'extract-event','81000000-0000-7000-8000-000000000001','update','{dates}',NULL,0.8,'2026-11-03Z','2026-11-03Z');
INSERT INTO scfd.subject_flags(post_id,content_hash,use_case,field,reason,candidate_id,confidence,created_at,resolved_at) VALUES
('40000000-0000-7000-8000-000000000003',decode(repeat('07',32),'hex'),'extract-event','match','unsure','80000000-0000-7000-8000-000000000001',0.4,'2026-11-03Z','2026-11-04Z');
INSERT INTO scfd.subject_keep_apart(left_subject_id,right_subject_id,created_at) VALUES('80000000-0000-7000-8000-000000000001','80000000-0000-7000-8000-000000000002','2026-11-03Z');
INSERT INTO scfd.subject_events(event_id,subject_id,subject_type,domain,type,occurrence_id,post_id,occurred_at,payload) VALUES
(gen_random_uuid(),'80000000-0000-7000-8000-000000000002','event','entertainment','occurrence.added','81000000-0000-7000-8000-000000000001','40000000-0000-7000-8000-000000000003','2026-11-03Z','{"label":"2026"}');

INSERT INTO scfd.tenants(id,slug,name,status,is_platform_credentials_allowed,created_at) VALUES('90000000-0000-7000-8000-000000000001','events','Events','active',true,'2026-11-01Z');
INSERT INTO scfd.api_keys(id,tenant_id,name,prefix,hash,scopes,created_at,expires_at,last_used_at,revoked_at,rotated_from) VALUES
('91000000-0000-7000-8000-000000000001','90000000-0000-7000-8000-000000000001','first','sk_one','hash-one','{posts:read}','2026-11-01Z','2027-01-01Z','2026-11-02Z','2026-11-03Z',NULL),
('91000000-0000-7000-8000-000000000002','90000000-0000-7000-8000-000000000001','second','sk_two','hash-two','{posts:read}','2026-11-03Z',NULL,NULL,NULL,'91000000-0000-7000-8000-000000000001');

INSERT INTO scfd.subscriptions(id,tenant_id,pipeline_id,type,mode_type,rules,context,is_ai_wanted,schema,max_staleness,backfill_mode_type,backfill_since,webhook_url,webhook_secret,endpoint_state,status,last_read_at,created_at,filter_key,name,selector,selector_version) VALUES
('92000000-0000-7000-8000-000000000001','90000000-0000-7000-8000-000000000001','30000000-0000-7000-8000-000000000001','channel','webhook','{"filter":"flats"}','{"app":"events"}',true,'wod.event.v1','1 hour','since','2026-10-01Z','https://hooks.example.com/a','secret-ref','degraded','active','2026-11-03Z','2026-11-01Z','flats','flats',NULL,NULL),
('92000000-0000-7000-8000-000000000002','90000000-0000-7000-8000-000000000001',NULL,'selector','pull','{}','{}',false,'wod.event.v1',NULL,'live',NULL,NULL,NULL,'healthy','active',NULL,'2026-11-01Z',NULL,'shows','{"subjects":{"types":["event"]},"contentSources":{"include":[{"contentSourceId":"20000000-0000-7000-8000-000000000002"}]}}',1),
('92000000-0000-7000-8000-000000000003','90000000-0000-7000-8000-000000000001',NULL,'tag','pull','{"tags":["type:event"]}','{}',false,NULL,NULL,'none',NULL,NULL,NULL,'healthy','archived',NULL,'2026-11-01Z',NULL,NULL,NULL,NULL);
INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,window_since,counts,updated_by,created_at) VALUES
('92000000-0000-7000-8000-000000000002',1,'{"subjects":{"types":["event"]}}','2026-10-01Z','{"matched":1}','operator','2026-11-01Z');
INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,post_id,post_key,revision,link_id,capture_id,run_id,reason,matched,occurred_at,delivery_state,attempts,next_attempt_at,last_status,last_error,delivered_at,payload) VALUES
('92000000-0000-7000-8000-000000000001',gen_random_uuid(),'item-1','post.new','40000000-0000-7000-8000-000000000001','olx:a1',2,'41000000-0000-7000-8000-000000000001','50000000-0000-7000-8000-000000000001','32000000-0000-7000-8000-000000000001','ingest',NULL,'2026-11-03Z','delivered',1,NULL,200,NULL,'2026-11-03Z','{"schema":"wod.event.v1","type":"post.new"}'),
('92000000-0000-7000-8000-000000000002',gen_random_uuid(),'item-2','post.changed','40000000-0000-7000-8000-000000000003','afisha:e1',1,NULL,NULL,NULL,'backfill','{"sources":true}','2026-11-03Z','retrying',2,'2026-11-05Z',500,'refused',NULL,'{"schema":"wod.event.v1"}');

INSERT INTO scfd.search_snapshots(id,tenant_id,expires_at,criteria,method,is_candidate_limit_reached,page_size,request_hash,reusable_until) VALUES
('a0000000-0000-7000-8000-000000000001','90000000-0000-7000-8000-000000000001','2027-01-01Z','{"searchText":"flat"}','{"type":"text"}',true,20,decode(repeat('08',32),'hex'),'2026-12-31Z');
INSERT INTO scfd.search_matches(search_id,position,post_id,link_id,revision,closeness) VALUES
('a0000000-0000-7000-8000-000000000001',1,'40000000-0000-7000-8000-000000000001','41000000-0000-7000-8000-000000000001',2,0.5);
